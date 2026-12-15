using System.Diagnostics;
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
/// at most a few mails a day, so a connection that stays open would buy nothing. When the connect or
/// the login fails with a timeout or a network error, it tries once more after a second. A refusal
/// by the server is not tried again: a second try gets the same answer. Nor is any failure from the
/// send on: the mail may have gone already. Every failure it knows (a timeout, a network or TLS error, a refusal) leaves as a <see cref="MailSendException"/> without the server's text; any other exception, such as the caller's own cancellation, goes on unchanged.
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
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly IOptions<SmtpMailOptions> _options;
    private readonly ILogger<SmtpMailSender> _logger;
    private readonly Func<SmtpClient> _newClient;
    private readonly TimeSpan _stepTimeout;
    private readonly TimeSpan _retryDelay;

    public SmtpMailSender(IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger)
        : this(options, logger, () => new SmtpClient(), StepTimeout, RetryDelay)
    {
    }

    /// <summary>For the tests: a client of their own, and shorter times.</summary>
    internal SmtpMailSender(
        IOptions<SmtpMailOptions> options, ILogger<SmtpMailSender> logger, Func<SmtpClient> newClient, TimeSpan stepTimeout, TimeSpan retryDelay)
    {
        _options = options;
        _logger = logger;
        _newClient = newClient;
        _stepTimeout = stepTimeout;
        _retryDelay = retryDelay;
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
            "Mail sent on attempt {Attempt} of {Attempts}: connect {ConnectMilliseconds} ms, login {LoginMilliseconds} ms, send {SendMilliseconds} ms",
            opened.Attempt, Attempts, (long)opened.Connect.TotalMilliseconds, (long)opened.Login.TotalMilliseconds, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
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
                await client.ConnectAsync(settings.Host, settings.Port, SecureSocketOptions.SslOnConnect, cancellationToken);
                var connect = Stopwatch.GetElapsedTime(started);
                step = LoginStep;
                await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
                return new Opened(client, attempt, connect, Stopwatch.GetElapsedTime(started) - connect);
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

    private sealed record Opened(SmtpClient Client, int Attempt, TimeSpan Connect, TimeSpan Login);
}
