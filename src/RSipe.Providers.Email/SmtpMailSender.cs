using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using RSipe.Lib.Mail;

namespace RSipe.Providers.Email;

/// <summary>
/// Sends each mail over its own SMTP connection with TLS from the first byte (port 465). RSipe sends
/// at most a few mails a day, so a connection that stays open would buy nothing. The sender looks the
/// server's addresses up itself and tries them in turn, so one silent address does not use up a whole
/// try. When the connect or the login fails with a timeout or a network error, or the TLS handshake
/// fails, it tries once more after a second. A wrong certificate or a refusal by the server is not tried
/// again: a second try gets the same answer. Nor is any failure from the send on: the mail may have gone
/// already. Every failure it knows (a timeout, a
/// network or TLS error, a refusal) leaves as a <see cref="MailSendException"/> without the server's
/// text; any other exception, such as the caller's own cancellation, goes on unchanged. The sender's own waits
/// and measured times come from the injected <see cref="TimeProvider"/>, so a test moves them with its own clock.
/// The timeouts it sets on the socket and on MailKit run in real time.
/// </summary>
public sealed class SmtpMailSender : IMailSender
{
    public const string SenderName = "noreply | RSipe";

    /// <summary>One mail gets at most this many tries of the connect and login steps.</summary>
    private const int Attempts = 2;

    private const string ConnectStep = "connect";
    private const string LoginStep = "login";
    private const string SendStep = "send";

    private static readonly Failure HandshakeFailed = new("the TLS handshake failed", CanTryAgain: true);

    // The lookup, the connects and the TLS handshake with the greeting of one try share this time.
    // After the connect MailKit applies it to each read and write on its own, not to the whole mail.
    // Two tries that time out then take 25 s with the pause, under Apache's ProxyTimeout of 30 s
    // (deploy/rsipe-com-ssl.conf): an invite is mailed inside the admin's request, and Apache would
    // cut a longer one before the app answers.
    internal static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(12);

    // One address gets this long to answer before the sender goes on to the next. The addresses answer
    // in 30 to 63 ms when they answer at all; a silent one costs 2 s at most, and the next family is
    // tried in turn, where MailKit would give the first address the whole step timeout.
    internal static readonly TimeSpan AddressTimeout = TimeSpan.FromSeconds(2);

    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly IOptions<SmtpMailOptions> _options;
    private readonly ILogger<SmtpMailSender> _logger;
    private readonly Func<SmtpClient> _newClient;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _lookup;
    private readonly Func<IPAddress, int, CancellationToken, Task<Socket>> _connectAddress;
    private readonly TimeSpan _stepTimeout;
    private readonly TimeSpan _addressTimeout;
    private readonly TimeSpan _retryDelay;
    private readonly TimeProvider _clock;

    public SmtpMailSender(IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger)
        : this(options, logger, () => new SmtpClient(), Dns.GetHostAddressesAsync, ConnectAddressAsync, StepTimeout, AddressTimeout, RetryDelay, TimeProvider.System)
    {
    }

    /// <summary>For the tests: a client and network steps of their own, shorter times and a clock of their own.</summary>
    internal SmtpMailSender(
        IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger, Func<SmtpClient> newClient,
        Func<string, CancellationToken, Task<IPAddress[]>> lookup, Func<IPAddress, int, CancellationToken, Task<Socket>> connectAddress,
        TimeSpan stepTimeout, TimeSpan addressTimeout, TimeSpan retryDelay, TimeProvider clock)
    {
        _options = options;
        _logger = logger;
        _newClient = newClient;
        _lookup = lookup;
        _connectAddress = connectAddress;
        _stepTimeout = stepTimeout;
        _addressTimeout = addressTimeout;
        _retryDelay = retryDelay;
        _clock = clock;
    }

    internal static async Task<Socket> ConnectAddressAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        var settings = _options.Value;
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(SenderName, settings.From));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new TextPart("plain") { Text = mail.Body };

        var opened = await OpenAsync(settings, cancellationToken);
        await using var client = opened.Client;
        var started = _clock.GetTimestamp();
        try
        {
            await client.SendAsync(new SmtpSendRequest(message), cancellationToken);
        }
        catch (Exception exception) when (Describe(exception, cancellationToken) is { } failure)
        {
            throw Failed(SendStep, opened.Attempt, failure, _clock.GetElapsedTime(started), opened.Ip, CertificateCheck.NoErrors, exception);
        }

        _logger.LogInformation(
            "Mail sent on attempt {Attempt} of {Attempts}: lookup {LookupMilliseconds} ms, connect to {Ip} in {ConnectMilliseconds} ms, TLS and greeting {TlsMilliseconds} ms, login {LoginMilliseconds} ms, send {SendMilliseconds} ms",
            opened.Attempt, Attempts, (long)opened.Lookup.TotalMilliseconds, opened.Ip, (long)opened.Connect.TotalMilliseconds,
            (long)opened.Tls.TotalMilliseconds, (long)opened.Login.TotalMilliseconds, (long)_clock.GetElapsedTime(started).TotalMilliseconds);
        await CloseAsync(client, cancellationToken);
    }

    // Connects and logs in, and tries once more after a timeout, a network error or a failed TLS
    // handshake that another try may pass.
    private async Task<Opened> OpenAsync(SmtpMailOptions settings, CancellationToken cancellationToken)
    {
        IPAddress? failedIp = null;
        for (var attempt = 1; ; attempt++)
        {
            var client = _newClient();
            client.Timeout = (int)_stepTimeout.TotalMilliseconds;
            // The same rule as MailKit's own, any error refuses the certificate; what was found is
            // kept for the retry and the log.
            var certificate = CertificateCheck.NoErrors;
            client.ServerCertificateValidationCallback = (_, _, chain, errors) =>
            {
                certificate = CertificateCheck.Of(errors, chain);
                return errors == SslPolicyErrors.None;
            };
            IPAddress? ip = null;
            var started = _clock.GetTimestamp();
            var step = ConnectStep;
            // One try's lookup, connects and TLS handshake with the greeting share this budget.
            using var tryTimer = new CancellationTokenSource(_stepTimeout, _clock);
            using var tryBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, tryTimer.Token);
            try
            {
                var connected = await ConnectSocketAsync(settings, attempt, failedIp, tryBudget, cancellationToken);
                var socket = connected.Socket;
                ip = connected.Ip;
                // MailKit sets its own timeouts only after the TLS handshake, so the socket carries the
                // rest of the try's time into it, and the try's token ends a handshake or greeting that
                // stays silent when the try's time ends.
                var remaining = _stepTimeout - _clock.GetElapsedTime(started);
                socket.ReceiveTimeout = (int)Math.Max(remaining.TotalMilliseconds, 1);
                socket.SendTimeout = (int)Math.Max(remaining.TotalMilliseconds, 1);
                var tlsStarted = _clock.GetTimestamp();
                await client.ConnectAsync(socket, settings.Host, settings.Port, SecureSocketOptions.SslOnConnect, tryBudget.Token);
                var tls = _clock.GetElapsedTime(tlsStarted);
                step = LoginStep;
                var loginStarted = _clock.GetTimestamp();
                await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
                return new Opened(client, attempt, connected.Lookup, connected.Ip, connected.Connect, tls, _clock.GetElapsedTime(loginStarted));
            }
            catch (Exception exception) when (Describe(exception, cancellationToken) is { } failure)
            {
                await client.DisposeAsync();
                var took = _clock.GetElapsedTime(started);
                var failed = Failed(step, attempt, failure, took, ip, certificate, exception);
                // A wrong certificate stays wrong. A handshake also gets no second try when it ran
                // past the try's time: .NET downloads revocation lists inside it, which no token
                // stops, and a second try could then end after Apache's 30 s.
                var handshakeIsFinal = failure == HandshakeFailed && (certificate.IsWrong || took > _stepTimeout);
                if (!failure.CanTryAgain || handshakeIsFinal || attempt == Attempts)
                    throw failed;

                if (step == ConnectStep)
                {
                    failedIp = ip;
                }
                await Task.Delay(_retryDelay, _clock, cancellationToken);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }
    }

    // Looks the addresses up and connects to them one by one, taking turns between the families. The
    // lookup and all the connects share the try budget the caller passes, which also bounds the TLS
    // handshake, so a try ends after the step timeout even when every address stays silent.
    private async Task<Connected> ConnectSocketAsync(SmtpMailOptions settings, int attempt, IPAddress? failedIp, CancellationTokenSource tryBudget, CancellationToken cancellationToken)
    {
        var started = _clock.GetTimestamp();
        IPAddress[] addresses;
        try
        {
            // On Linux the token does not stop a lookup that is already running, so WaitAsync ends the
            // wait when the try's budget ends, whatever the lookup itself does.
            addresses = await _lookup(settings.Host, tryBudget.Token).WaitAsync(tryBudget.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException();
        }

        var lookup = _clock.GetElapsedTime(started);
        Exception? lastFailure = null;
        // One line per address that failed or stayed silent: its IP, the milliseconds and the socket
        // error. The mail server's addresses are public and belong to no person; a member's address
        // never appears.
        // The address the last try failed on goes last: another one may do better.
        foreach (var ip in TakeTurns(addresses).OrderBy(address => address.Equals(failedIp)))
        {
            if (tryBudget.IsCancellationRequested)
                break;

            using var ipTimer = new CancellationTokenSource(_addressTimeout, _clock);
            using var ipBudget = CancellationTokenSource.CreateLinkedTokenSource(tryBudget.Token, ipTimer.Token);
            var ipStarted = _clock.GetTimestamp();
            try
            {
                var socket = await _connectAddress(ip, settings.Port, ipBudget.Token);
                return new Connected(socket, ip, lookup, _clock.GetElapsedTime(ipStarted));
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A silent address is the last failure too, so the summary line names a timeout when
                // the last address stayed silent, not an earlier address's socket error.
                lastFailure = new TimeoutException();
                _logger.LogWarning("Mail attempt {Attempt} of {Attempts}: the address {Ip} did not answer within {Milliseconds} ms",
                    attempt, Attempts, ip, (long)_clock.GetElapsedTime(ipStarted).TotalMilliseconds);
            }
            catch (SocketException exception)
            {
                lastFailure = exception;
                _logger.LogWarning("Mail attempt {Attempt} of {Attempts}: the address {Ip} failed after {Milliseconds} ms (socket error {SocketError})",
                    attempt, Attempts, ip, (long)_clock.GetElapsedTime(ipStarted).TotalMilliseconds, exception.SocketErrorCode);
            }
        }

        // No address connected: the caller's cancellation wins, then the try's own timeout, else the
        // last address's failure (a silent address counts as a timeout), as MailKit does. The linked
        // budget cannot tell the caller's cancellation from the try's own, so the caller's token is
        // checked on its own.
        if (cancellationToken.IsCancellationRequested)
            throw new OperationCanceledException(cancellationToken);
        if (tryBudget.IsCancellationRequested)
            throw new TimeoutException();
        throw lastFailure ?? new TimeoutException();
    }

    // Takes turns between the address families, each in the order the lookup gave them.
    private static IEnumerable<IPAddress> TakeTurns(IPAddress[] addresses) =>
        addresses.GroupBy(address => address.AddressFamily)
            .SelectMany(family => family.Index())
            .OrderBy(entry => entry.Index)
            .Select(entry => entry.Item);

    // The mail has gone, so a failure to close the connection is only logged.
    private async Task CloseAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("The mail went out, but closing the connection failed: {ExceptionType}", exception.GetType().Name);
        }
    }

    // Logs the failed attempt, and returns the exception for the caller. It names the step and the
    // attempt, and holds no text of the server or the address, which the server's reply often names.
    private MailSendException Failed(
        string step, int attempt, Failure failure, TimeSpan took, IPAddress? ip, CertificateCheck certificate, Exception exception)
    {
        // The types, the certificate errors and the socket error hold no member's address: they are
        // what tells a DNS failure, a TCP timeout, a TLS stall and a refused certificate apart. The
        // IP is the mail server's, or "none" when no connect went through.
        var chain = Chain(exception).ToList();
        _logger.LogWarning(
            "Mail attempt {Attempt} of {Attempts} failed at the {Step} step after {Milliseconds} ms (IP {Ip}): {Failure} ({ExceptionType}, innermost {InnermostType}, socket error {SocketError}); certificate errors {CertificateErrors}",
            attempt, Attempts, step, (long)took.TotalMilliseconds, (object?)ip ?? "none", failure.Reason, exception.GetType().Name, chain[^1].GetType().Name,
            chain.OfType<SocketException>().FirstOrDefault()?.SocketErrorCode.ToString() ?? "none", certificate);
        return new MailSendException($"The mail could not be sent: {failure.Reason} (step {step}, attempt {attempt} of {Attempts}).");
    }

    // Says what failed, or returns null for an exception that is not a mail failure (the caller's own
    // cancellation, or a bug), which goes on as it is. MailKit wraps a timeout or a lost connection
    // during the TLS handshake in an SslHandshakeException, so a timeout or a network error counts
    // when it is anywhere in the chain of inner exceptions.
    private static Failure? Describe(Exception exception, CancellationToken cancellationToken)
    {
        var chain = Chain(exception).ToList();
        if (cancellationToken.IsCancellationRequested && chain.Any(inner => inner is OperationCanceledException))
            return null;

        return exception switch
        {
            SmtpCommandException command => new($"the mail server refused it: {command.ErrorCode}, SMTP status {(int)command.StatusCode}", CanTryAgain: false),
            SmtpProtocolException => new("the mail server broke off the SMTP conversation", CanTryAgain: false),
            _ when chain.Any(inner => inner is TimeoutException or OperationCanceledException) => new("the connection timed out", CanTryAgain: true),
            _ when chain.Any(inner => inner is IOException or SocketException) => new("the connection failed", CanTryAgain: true),
            SslHandshakeException => HandshakeFailed,
            AuthenticationException => new("the mail server refused the login", CanTryAgain: false),
            _ => null,
        };
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
    }

    private sealed record Failure(string Reason, bool CanTryAgain);

    /// <summary>What .NET found wrong with the server's certificate, and with the chain to its root.</summary>
    internal sealed record CertificateCheck(SslPolicyErrors Errors, X509ChainStatusFlags ChainStatus)
    {
        // The list of revoked certificates or a certificate in between did not arrive.
        private const X509ChainStatusFlags Unfinished =
            X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation | X509ChainStatusFlags.PartialChain;

        public static CertificateCheck NoErrors { get; } = new(SslPolicyErrors.None, X509ChainStatusFlags.NoError);

        // A certificate that could not be checked may pass on a second try. Every other error stays.
        public bool IsWrong => Errors != SslPolicyErrors.None
            && (Errors != SslPolicyErrors.RemoteCertificateChainErrors
                || ChainStatus == X509ChainStatusFlags.NoError
                || (ChainStatus & ~Unfinished) != 0);

        public static CertificateCheck Of(SslPolicyErrors errors, X509Chain? chain) => new(
            errors,
            chain?.ChainStatus.Aggregate(X509ChainStatusFlags.NoError, (all, entry) => all | entry.Status) ?? X509ChainStatusFlags.NoError);

        public override string ToString() => this switch
        {
            { Errors: SslPolicyErrors.None } => "none",
            { ChainStatus: X509ChainStatusFlags.NoError } => Errors.ToString(),
            _ => $"{Errors} ({ChainStatus})",
        };
    }

    private sealed record Connected(Socket Socket, IPAddress Ip, TimeSpan Lookup, TimeSpan Connect);

    private sealed record Opened(SmtpClient Client, int Attempt, TimeSpan Lookup, IPAddress Ip, TimeSpan Connect, TimeSpan Tls, TimeSpan Login);
}
