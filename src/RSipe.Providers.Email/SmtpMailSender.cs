using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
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
/// server's addresses up itself and gives each one 2 s to connect, taking turns between the address
/// families in the order of the lookup, so one silent address does not use up a whole try; the lookup
/// and the connects of a try share the step timeout. When the connect or the login fails with a timeout
/// or a network error, it tries once more after a second. A refusal by the server is not tried again:
/// a second try gets the same answer. Nor is any failure from the send on: the mail may have gone
/// already. Every failure it knows (a timeout, a network or TLS error, a refusal) leaves as a
/// <see cref="MailSendException"/> without the server's text; any other exception, such as the caller's
/// own cancellation, goes on unchanged.
/// </summary>
public sealed class SmtpMailSender : IMailSender
{
    public const string SenderName = "noreply | RSipe";

    /// <summary>One mail gets at most this many tries of the connect and login steps.</summary>
    private const int Attempts = 2;

    private const string ConnectStep = "connect";
    private const string LoginStep = "login";
    private const string SendStep = "send";

    // MailKit applies the timeout to each step on its own (connect, each read and write), not to the whole mail.
    // Two timed-out connects then take 25 s, under Apache's ProxyTimeout of 30 s (deploy/rsipe-com-ssl.conf):
    // an invite is mailed inside the admin's request, and Apache would cut a longer one before the app answers.
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(12);

    // One address gets this long to answer before the sender goes on to the next. The addresses answer
    // in 30 to 45 ms when they answer at all; a silent one costs 2 s at most, and the next family is
    // tried in turn, where MailKit would give the first address the whole step timeout.
    private static readonly TimeSpan AddressTimeout = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly IOptions<SmtpMailOptions> _options;
    private readonly ILogger<SmtpMailSender> _logger;
    private readonly Func<SmtpClient> _newClient;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _lookup;
    private readonly Func<IPAddress, int, CancellationToken, Task<Socket>> _connectAddress;
    private readonly TimeSpan _stepTimeout;
    private readonly TimeSpan _addressTimeout;
    private readonly TimeSpan _retryDelay;

    public SmtpMailSender(IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger)
        : this(options, logger, () => new SmtpClient(), LookupAsync, ConnectAddressAsync, StepTimeout, AddressTimeout, RetryDelay)
    {
    }

    /// <summary>For the tests: a client and network steps of their own, and shorter times.</summary>
    internal SmtpMailSender(
        IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger, Func<SmtpClient> newClient,
        Func<string, CancellationToken, Task<IPAddress[]>> lookup, Func<IPAddress, int, CancellationToken, Task<Socket>> connectAddress,
        TimeSpan stepTimeout, TimeSpan addressTimeout, TimeSpan retryDelay)
    {
        _options = options;
        _logger = logger;
        _newClient = newClient;
        _lookup = lookup;
        _connectAddress = connectAddress;
        _stepTimeout = stepTimeout;
        _addressTimeout = addressTimeout;
        _retryDelay = retryDelay;
    }

    internal static Task<IPAddress[]> LookupAsync(string host, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(host, cancellationToken);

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
        var started = Stopwatch.GetTimestamp();
        try
        {
            await client.SendAsync(new SmtpSendRequest(message), cancellationToken);
        }
        catch (Exception exception) when (Describe(exception, cancellationToken) is { } failure)
        {
            throw Failed(SendStep, opened.Attempt, failure, Stopwatch.GetElapsedTime(started), exception);
        }

        _logger.LogInformation(
            "Mail sent on attempt {Attempt} of {Attempts}: lookup {LookupMilliseconds} ms, connect to {Ip} in {ConnectMilliseconds} ms, TLS and greeting {TlsMilliseconds} ms, login {LoginMilliseconds} ms, send {SendMilliseconds} ms",
            opened.Attempt, Attempts, (long)opened.Lookup.TotalMilliseconds, opened.Ip, (long)opened.Connect.TotalMilliseconds,
            (long)opened.Tls.TotalMilliseconds, (long)opened.Login.TotalMilliseconds, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        await CloseAsync(client, cancellationToken);
    }

    // Connects and logs in, and tries once more after a timeout or a network error.
    private async Task<Opened> OpenAsync(SmtpMailOptions settings, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var client = _newClient();
            client.Timeout = (int)_stepTimeout.TotalMilliseconds;
            var started = Stopwatch.GetTimestamp();
            var step = ConnectStep;
            try
            {
                var connected = await ConnectSocketAsync(settings, attempt, cancellationToken);
                var socket = connected.Socket;
                // MailKit sets its own timeouts only after the TLS handshake, so the socket carries the
                // step timeout into it: a handshake that stays silent ends after the step timeout.
                socket.ReceiveTimeout = (int)_stepTimeout.TotalMilliseconds;
                socket.SendTimeout = (int)_stepTimeout.TotalMilliseconds;
                var tlsStarted = Stopwatch.GetTimestamp();
                await client.ConnectAsync(socket, settings.Host, settings.Port, SecureSocketOptions.SslOnConnect, cancellationToken);
                var tls = Stopwatch.GetElapsedTime(tlsStarted);
                step = LoginStep;
                var loginStarted = Stopwatch.GetTimestamp();
                await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
                return new Opened(client, attempt, connected.Lookup, connected.Ip, connected.Connect, tls, Stopwatch.GetElapsedTime(loginStarted));
            }
            catch (Exception exception) when (Describe(exception, cancellationToken) is { } failure)
            {
                await client.DisposeAsync();
                var failed = Failed(step, attempt, failure, Stopwatch.GetElapsedTime(started), exception);
                if (!failure.CanTryAgain || attempt == Attempts)
                    throw failed;

                await Task.Delay(_retryDelay, cancellationToken);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }
    }

    // Looks the addresses up and connects to them one by one, taking turns between the families. The
    // lookup and all the connects share the step timeout of this try, so a try ends after that time
    // even when every address stays silent.
    private async Task<Connected> ConnectSocketAsync(SmtpMailOptions settings, int attempt, CancellationToken cancellationToken)
    {
        using var tryBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        tryBudget.CancelAfter(_stepTimeout);
        var started = Stopwatch.GetTimestamp();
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

        var lookup = Stopwatch.GetElapsedTime(started);
        Exception? lastFailure = null;
        foreach (var ip in TakeTurns(addresses))
        {
            var remaining = _stepTimeout - Stopwatch.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
                break;

            using var ipBudget = CancellationTokenSource.CreateLinkedTokenSource(tryBudget.Token);
            ipBudget.CancelAfter(remaining < _addressTimeout ? remaining : _addressTimeout);
            var ipStarted = Stopwatch.GetTimestamp();
            try
            {
                var socket = await _connectAddress(ip, settings.Port, ipBudget.Token);
                return new Connected(socket, ip, lookup, Stopwatch.GetElapsedTime(ipStarted));
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                LogIp(attempt, ip, Stopwatch.GetElapsedTime(ipStarted), null);
            }
            catch (Exception exception) when (exception is IOException or SocketException)
            {
                lastFailure = exception;
                LogIp(attempt, ip, Stopwatch.GetElapsedTime(ipStarted), exception);
            }
        }

        // No address connected: the try's own timeout wins, else the last address's failure, as MailKit does.
        if (tryBudget.IsCancellationRequested)
            throw new TimeoutException();
        throw lastFailure ?? new TimeoutException();
    }

    // Takes turns between the address families, each in the order the lookup gave them, so one silent
    // family does not use up the whole try.
    private static IEnumerable<IPAddress> TakeTurns(IPAddress[] addresses)
    {
        var families = addresses.GroupBy(address => address.AddressFamily).Select(group => new Queue<IPAddress>(group)).ToList();
        while (families.Any(family => family.Count > 0))
        {
            foreach (var family in families)
            {
                if (family.Count > 0)
                {
                    yield return family.Dequeue();
                }
            }
        }
    }

    // One line per address that failed or stayed silent: its IP, the milliseconds and the socket error.
    // The mail server's addresses are public and belong to no person; a member's address never appears.
    private void LogIp(int attempt, IPAddress ip, TimeSpan took, Exception? failure)
    {
        if (failure is null)
        {
            _logger.LogWarning("Mail attempt {Attempt} of {Attempts}: the address {Ip} did not answer within {Milliseconds} ms (socket error none)",
                attempt, Attempts, ip, (long)took.TotalMilliseconds);
            return;
        }

        _logger.LogWarning("Mail attempt {Attempt} of {Attempts}: the address {Ip} failed after {Milliseconds} ms (socket error {SocketError})",
            attempt, Attempts, ip, (long)took.TotalMilliseconds, (failure as SocketException)?.SocketErrorCode.ToString() ?? "none");
    }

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
    private MailSendException Failed(string step, int attempt, Failure failure, TimeSpan took, Exception exception)
    {
        // The types, and the socket error when there is one, hold no address: they are what tells a
        // DNS failure, a TCP timeout and a TLS stall apart.
        var chain = Chain(exception).ToList();
        _logger.LogWarning(
            "Mail attempt {Attempt} of {Attempts} failed at the {Step} step after {Milliseconds} ms: {Failure} ({ExceptionType}, innermost {InnermostType}, socket error {SocketError})",
            attempt, Attempts, step, (long)took.TotalMilliseconds, failure.Reason, exception.GetType().Name, chain[^1].GetType().Name,
            chain.OfType<SocketException>().FirstOrDefault()?.SocketErrorCode.ToString() ?? "none");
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
            SslHandshakeException => new("the TLS handshake failed", CanTryAgain: false),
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

    private sealed record Connected(Socket Socket, IPAddress Ip, TimeSpan Lookup, TimeSpan Connect);

    private sealed record Opened(SmtpClient Client, int Attempt, TimeSpan Lookup, IPAddress Ip, TimeSpan Connect, TimeSpan Tls, TimeSpan Login);
}
