using System.Net;
using System.Net.Sockets;
using System.Text;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using RSipe.App.Tests.Support;
using RSipe.Lib.Mail;
using RSipe.Providers.Email;

namespace RSipe.App.Tests;

// The SMTP sender: it looks the addresses up itself, gives each one a short budget and takes turns
// between the families, retries the connect and login steps once, and failures name the step and the
// attempt but never the server's text or a member's address.
public sealed class SmtpMailSenderTests
{
    private const string Address = "mia@example.com";

    // Documentation addresses (RFC 3849 and RFC 5737): no real host answers to them.
    private static readonly IPAddress V6A = IPAddress.Parse("2001:db8::1");
    private static readonly IPAddress V6B = IPAddress.Parse("2001:db8::2");
    private static readonly IPAddress V4A = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress V4B = IPAddress.Parse("192.0.2.2");

    private static readonly OutgoingMail Mail = new(Address, "123456 is your RSipe code", "Hi Mia");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Send_AnAddressStaysSilent_TakesTheNextFamilyInTurnAndSends()
    {
        var script = new Script { Addresses = [V6A, V6B, V4A, V4B] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        // The lookup listed both IPv6 addresses first; the sender takes turns, so the first IPv4
        // address comes after one silent IPv6 address, not after both.
        Assert.Equal([V6A, V4A], script.ConnectCalls);
        Assert.Equal(["lookup", "connect", "connect", "tls", "login", "send", "disconnect"], script.Calls);
        Assert.Contains(logs.Lines, line => line.Contains("Warning", StringComparison.Ordinal) && line.Contains($"the address {V6A} did not answer within", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("Mail sent on attempt 1 of 2", StringComparison.Ordinal) && line.Contains("lookup", StringComparison.Ordinal) && line.Contains($"connect to {V4A} in", StringComparison.Ordinal) && line.Contains("TLS and greeting", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Send_AnAddressFailsAtOnce_GoesOnToTheNext()
    {
        var script = new Script { Addresses = [V4A, V4B] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new SocketException((int)SocketError.ConnectionRefused), Silent: false));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Equal([V4A, V4B], script.ConnectCalls);
        Assert.Contains(logs.Lines, line => line.Contains($"the address {V4A} failed after", StringComparison.Ordinal) && line.Contains("socket error ConnectionRefused", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("Mail sent on attempt 1 of 2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_EveryAddressFails_TriesAgainAndThrowsTheConnectionFailure()
    {
        // Every connect is refused, on both addresses of both tries: the failure that leaves is the
        // last address's socket error, not a timeout, and the log line names it.
        var script = new Script { Addresses = [V4A, V4B] };
        for (var i = 0; i < 4; i++)
        {
            script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new SocketException((int)SocketError.ConnectionRefused), Silent: false));
        }
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal([V4A, V4B, V4A, V4B], script.ConnectCalls);
        Assert.Equal("The mail could not be sent: the connection failed (step connect, attempt 2 of 2).", exception.Message);
        Assert.Contains(logs.Lines, line => line.Contains("failed at the connect step", StringComparison.Ordinal) && line.Contains("socket error ConnectionRefused", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_AnAddressFailsThenTheNextStaysSilent_TheSummaryNamesTheTimeout()
    {
        // The first address is refused, the second stays silent: the summary line names what hung
        // last, a timeout, while the per-address line keeps the refusal's socket error.
        var script = new Script { Addresses = [V4A, V4B] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new SocketException((int)SocketError.ConnectionRefused), Silent: false));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new SocketException((int)SocketError.ConnectionRefused), Silent: false));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal([V4A, V4B, V4A, V4B], script.ConnectCalls);
        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Contains(logs.Lines, line => line.Contains("failed at the connect step", StringComparison.Ordinal) && line.Contains("the connection timed out", StringComparison.Ordinal) && line.Contains("socket error none", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains($"the address {V4A} failed after", StringComparison.Ordinal) && line.Contains("socket error ConnectionRefused", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_NoAddressAnswers_TheAddressesShareTheTryBudget()
    {
        // Four silent addresses at 200 ms each would take 800 ms per try on their own budgets. The
        // try's 300 ms is shared, so each try ends after about 300 ms, having tried only some of them.
        var script = new Script { Addresses = [V6A, V6B, V4A, V4B] };
        for (var i = 0; i < 8; i++)
        {
            script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        }
        var (sender, _) = NewSender(script, stepTimeout: TimeSpan.FromMilliseconds(300), addressTimeout: TimeSpan.FromMilliseconds(200), retryDelay: TimeSpan.FromMilliseconds(50));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        // Not every address was tried in each try (that would be 8 calls), and the two tries plus the
        // pause stay near two times 300 ms, not 800 ms each.
        Assert.InRange(script.ConnectCalls.Count, 2, 7);
        Assert.InRange(watch.Elapsed, TimeSpan.FromMilliseconds(550), TimeSpan.FromMilliseconds(1500));
    }

    [Fact]
    public async Task Send_TheLookupStalls_ItSharesTheTryBudget()
    {
        var script = new Script { LookupStalls = true };
        var (sender, _) = NewSender(script, stepTimeout: TimeSpan.FromMilliseconds(300), retryDelay: TimeSpan.FromMilliseconds(50));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(["lookup", "lookup"], script.Calls);
        Assert.InRange(watch.Elapsed, TimeSpan.FromMilliseconds(400), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Send_TheTlsHandshakeStalls_ItEndsWithTheTryBudget()
    {
        // The fake handshake never answers and waits on the token the sender passes, so only a try
        // budget that reaches the handshake ends it. Two tries then take two budgets and the pause,
        // not a fresh budget for the handshake on top of each try's connects.
        var script = new Script { Addresses = [V4A], TlsStalls = true };
        var (sender, _) = NewSender(script, stepTimeout: TimeSpan.FromMilliseconds(300), retryDelay: TimeSpan.FromMilliseconds(50));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(["lookup", "connect", "tls", "lookup", "connect", "tls"], script.Calls);
        Assert.InRange(watch.Elapsed, TimeSpan.FromMilliseconds(550), TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task Send_ConnectTimesOutOnce_TriesAgainAndSends()
    {
        var script = new Script { Addresses = [V4A] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Equal(["lookup", "connect", "lookup", "connect", "tls", "login", "send", "disconnect"], script.Calls);
        Assert.Equal(2, script.Clients);
        Assert.Contains(logs.Lines, line => line.Contains("Warning", StringComparison.Ordinal) && line.Contains("attempt 1 of 2 failed at the connect step", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("Mail sent on attempt 2 of 2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_DnsFailsOnce_LogsTheInnermostTypeAndTheSocketError()
    {
        var script = new Script { Addresses = [V4A] };
        script.LookupFaults.Add(new SocketException((int)SocketError.HostNotFound));
        script.LookupFaults.Add(null);
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Contains(logs.Lines, line => line.Contains("the connection failed (SocketException, innermost SocketException, socket error HostNotFound)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_LoginLosesTheConnectionOnce_TriesAgainAndSends()
    {
        var script = new Script { Addresses = [V4A] };
        script.LoginFaults.Add(new IOException("reset"));
        script.LoginFaults.Add(null);
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Equal(["lookup", "connect", "tls", "login", "lookup", "connect", "tls", "login", "send", "disconnect"], script.Calls);
        Assert.Contains(logs.Lines, line => line.Contains("failed at the login step", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_ConnectTimesOutTwice_ThrowsAfterTwoTries_WithoutSending()
    {
        var script = new Script { Addresses = [V4A] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "lookup", "connect"], script.Calls);
        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("Warning", StringComparison.Ordinal) && line.Contains("failed at the connect step", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Send_ServerRefusesTheLogin_IsNotTriedAgain_AndHoldsNoServerText()
    {
        // MailKit throws an AuthenticationException for a 535, with the server's text (and the address) in its message.
        var refusal = new AuthenticationException(
            $"535: 5.7.8 no account for {Address}",
            new SmtpCommandException(SmtpErrorCode.UnexpectedStatusCode, SmtpStatusCode.AuthenticationInvalidCredentials, $"535 no account for {Address}"));
        var script = new Script { Addresses = [V4A] };
        script.LoginFaults.Add(refusal);
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "tls", "login"], script.Calls);
        Assert.Equal("The mail could not be sent: the mail server refused the login (step login, attempt 1 of 2).", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("mia", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Send_ServerBreaksOffTheConversation_IsNotTriedAgain()
    {
        var script = new Script { Addresses = [V4A] };
        script.LoginFaults.Add(new SmtpProtocolException("the server said hi in Dutch to mia@example.com"));
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "tls", "login"], script.Calls);
        Assert.Equal("The mail could not be sent: the mail server broke off the SMTP conversation (step login, attempt 1 of 2).", exception.Message);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Send_CertificateIsNotTrusted_IsNotTriedAgain()
    {
        var untrusted = new SslHandshakeException("untrusted", new System.Security.Authentication.AuthenticationException("certificate"));
        var script = new Script { Addresses = [V4A] };
        script.TlsFaults.Add(untrusted);
        var (sender, _) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "tls"], script.Calls);
        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 1 of 2).", exception.Message);
    }

    [Fact]
    public async Task Send_AnAddressConnects_TlsGetsTheHostNameNotTheIp()
    {
        var script = new Script { Addresses = [V4A] };
        var (sender, _) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        // The socket went to the address the lookup gave; MailKit gets the host name, which the
        // certificate is checked against.
        Assert.Equal([V4A], script.ConnectCalls);
        Assert.Equal("smtp.example.com", script.TlsHost);
    }

    [Fact]
    public async Task Send_TheSendTimesOut_IsNotTriedAgain_BecauseTheMailMayHaveGone()
    {
        var script = new Script { Addresses = [V4A], SendFault = new TimeoutException() };
        var (sender, _) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "tls", "login", "send"], script.Calls);
        Assert.Contains("step send, attempt 1 of 2", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Send_ServerRefusesTheMail_ThrowsWithTheCodesOnly()
    {
        var refusal = new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, $"550 {Address} is unknown");
        var script = new Script { Addresses = [V4A], SendFault = refusal };
        var (sender, _) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Contains("RecipientNotAccepted, SMTP status 550", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("mia", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Send_ClosingFailsAfterTheMailWent_IsNotAFailure()
    {
        var script = new Script { Addresses = [V4A], DisconnectFault = new IOException("closed") };
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Equal(["lookup", "connect", "tls", "login", "send", "disconnect"], script.Calls);
        Assert.Contains(logs.Lines, line => line.Contains("closing the connection failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_ServerRefusesWhileTheCallerCancels_StillThrowsWithoutTheServerText()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var refusal = new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, $"550 {Address} is unknown");
        // The caller cancels during the connect; the fakes go on, so the refusal still surfaces.
        var script = new Script { Addresses = [V4A], SendFault = refusal, CancelOnConnect = cancel };
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, cancel.Token));

        Assert.DoesNotContain("mia", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Send_TheCallerCancels_ThrowsTheCancellationAsItIs_WithoutASecondTry()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var script = new Script { Addresses = [V4A], CancelOnConnect = cancel };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new OperationCanceledException(cancel.Token), Silent: false));
        var (sender, _) = NewSender(script);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendAsync(Mail, cancel.Token));

        Assert.Equal(["lookup", "connect"], script.Calls);
    }

    [Fact]
    public async Task Send_TheCallerCancelsBetweenAddressesOnTheLastTry_ThrowsTheCancellationAsItIs()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        // Attempt 1 fails at the lookup, so there is a second try. The caller cancels during the
        // first connect of that try, which then fails at once: the cancellation lands between two
        // addresses, where the linked try budget cannot tell it from the try's own timeout.
        var script = new Script { Addresses = [V4A, V4B], CancelOnConnect = cancel };
        script.LookupFaults.Add(new SocketException((int)SocketError.HostNotFound));
        script.LookupFaults.Add(null);
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: new SocketException((int)SocketError.ConnectionRefused), Silent: false));
        var (sender, _) = NewSender(script);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendAsync(Mail, cancel.Token));

        Assert.Equal([V4A], script.ConnectCalls);
    }

    // A server that accepts the connection and never answers: the real MailKit client must give up
    // when the try's budget ends, on each of the two tries, so a mail fails after about two times that budget.
    [Fact]
    public async Task Send_ServerNeverAnswers_FailsAfterTwoTimeouts_WithTheStepAndNoAddress()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var accepted = new List<TcpClient>();
        var accepting = Task.Run(async () =>
        {
            while (true)
            {
                accepted.Add(await listener.AcceptTcpClientAsync(Token));
            }
        }, Token);
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port, User = "u", Password = "p", From = "noreply@example.com" };
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new SmtpClient(),
            Dns.GetHostAddressesAsync, SmtpMailSender.ConnectAddressAsync,
            TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(50));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        var took = watch.Elapsed;
        listener.Stop();
        await Assert.ThrowsAnyAsync<Exception>(() => accepting);
        foreach (var client in accepted)
        {
            client.Dispose();
        }
        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.InRange(took, TimeSpan.FromMilliseconds(600), TimeSpan.FromSeconds(10));
        Assert.Equal(2, accepted.Count);
        Assert.Contains(logs.Lines, line => line.Contains("(SslHandshakeException, innermost TaskCanceledException, socket error none)", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    // A silent address eats most of the try's budget and a real listener that never answers takes the
    // TLS handshake then: the handshake must end with the try, not after a fresh timeout of its own.
    [Fact]
    public async Task Send_ASilentAddressThenASilentHandshake_TwoTriesShareTheTryBudget()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var accepted = new List<TcpClient>();
        var accepting = Task.Run(async () =>
        {
            while (true)
            {
                accepted.Add(await listener.AcceptTcpClientAsync(Token));
            }
        }, Token);
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "localhost", Port = ((IPEndPoint)listener.LocalEndpoint).Port, User = "u", Password = "p", From = "noreply@example.com" };
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new SmtpClient(),
            (host, cancellationToken) => Task.FromResult<IPAddress[]>([V6A, IPAddress.Loopback]),
            async (ip, port, cancellationToken) =>
            {
                if (ip.Equals(V6A))
                {
                    // A dead route: it never answers, and only the sender's budget ends the wait.
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                return await SmtpMailSender.ConnectAddressAsync(ip, port, cancellationToken);
            },
            TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(50));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        var took = watch.Elapsed;
        listener.Stop();
        await Assert.ThrowsAnyAsync<Exception>(() => accepting);
        foreach (var client in accepted)
        {
            client.Dispose();
        }
        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        // Each try: the silent address takes 200 ms, the connect is instant, and the handshake ends
        // with the try at 300 ms, not at 200 + 300 ms. Two tries and the pause stay near 650 ms;
        // with a handshake timeout of its own they would take over 1 s.
        Assert.InRange(took, TimeSpan.FromMilliseconds(550), TimeSpan.FromMilliseconds(950));
        Assert.Equal(2, accepted.Count);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step", StringComparison.Ordinal)));
        Assert.Contains(logs.Lines, line => line.Contains($"the address {V6A} did not answer within", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    private static (SmtpMailSender Sender, LogCapture Logs) NewSender(Script script, TimeSpan? stepTimeout = null, TimeSpan? addressTimeout = null, TimeSpan? retryDelay = null)
    {
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "smtp.example.com", Port = 465, User = "u", Password = "p", From = "noreply@example.com" };
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new ScriptedClient(script),
            script.LookupAsync, script.ConnectAsync,
            stepTimeout ?? TimeSpan.FromSeconds(1), addressTimeout ?? TimeSpan.FromMilliseconds(100), retryDelay ?? TimeSpan.Zero);
        return (sender, logs);
    }

    private static ILogger<SmtpMailSender> NewLogger(LogCapture logs) =>
        LoggerFactory.Create(builder => builder.AddProvider(logs)).CreateLogger<SmtpMailSender>();

    // What each step does, in order of its calls: a fault is thrown, null goes through.
    private sealed class Script
    {
        public List<string> Calls { get; } = [];

        public int Clients { get; set; }

        public IPAddress[] Addresses { get; set; } = [V4A];

        public bool LookupStalls { get; set; }

        public List<IPAddress> ConnectCalls { get; } = [];

        public string? TlsHost { get; set; }

        public bool TlsStalls { get; set; }

        public Faults LookupFaults { get; } = new();

        public Queue<ConnectOutcome> ConnectOutcomes { get; } = new();

        public Faults TlsFaults { get; } = new();

        public Faults LoginFaults { get; } = new();

        public Exception? SendFault { get; set; }

        public Exception? DisconnectFault { get; set; }

        // Set to cancel a token during the connect call, for the tests that cancel mid-flow.
        public CancellationTokenSource? CancelOnConnect { get; set; }

        public async Task<IPAddress[]> LookupAsync(string host, CancellationToken cancellationToken)
        {
            Calls.Add("lookup");
            if (LookupStalls)
            {
                // Ignores the token, like a DNS lookup that hangs on Linux: only the sender's WaitAsync
                // ends the wait, so the test fails without it.
                await Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None);
            }
            if (LookupFaults.TryDequeue(out var fault) && fault is not null)
            {
                throw fault;
            }
            return Addresses;
        }

        // One call per address, in the order the sender tries them: Silent never ends (the sender's
        // budget cancels it), Fault throws, and with neither the call goes through with a dummy socket.
        public async Task<Socket> ConnectAsync(IPAddress ip, int port, CancellationToken cancellationToken)
        {
            Calls.Add("connect");
            ConnectCalls.Add(ip);
            if (CancelOnConnect is not null)
            {
                await CancelOnConnect.CancelAsync();
            }
            var outcome = ConnectOutcomes.Count > 0 ? ConnectOutcomes.Dequeue() : new ConnectOutcome(Fault: null, Silent: false);
            if (outcome.Silent)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            if (outcome.Fault is not null)
            {
                throw outcome.Fault;
            }
            // The fake never connects it; one family keeps the test independent of the machine's IPv6 support.
            return new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        }
    }

    // What one connect call does: throw the fault, stay silent, or go through.
    private sealed record ConnectOutcome(Exception? Fault, bool Silent);

    // The faults of one step, one for each call in turn: null lets the call through. Calls after the list go through.
    private sealed class Faults : Queue<Exception?>
    {
        public void Add(Exception? fault) => Enqueue(fault);
    }

    private sealed class ScriptedClient : SmtpClient
    {
        private readonly Script _script;

        public ScriptedClient(Script script)
        {
            _script = script;
            script.Clients++;
        }

        // The sender hands over a connected socket and the host name. The fake keeps the host (the
        // certificate is checked against it, not against the IP) and disposes the socket, which the
        // real client owns from here on.
        public override Task ConnectAsync(Socket socket, string host, int port, SecureSocketOptions options, CancellationToken cancellationToken = default)
        {
            socket.Dispose();
            _script.TlsHost = host;
            if (_script.TlsStalls)
            {
                return Stall("tls", cancellationToken);
            }
            return Step("tls", _script.TlsFaults.TryDequeue(out var fault) ? fault : null);
        }

        // Never answers; only the token the sender passes ends the wait. The fallback keeps a sender
        // that passes no try budget from hanging the test run: the mail then goes out and the test
        // fails on its assertion.
        private async Task Stall(string name, CancellationToken cancellationToken)
        {
            _script.Calls.Add(name);
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
        }

        public override Task AuthenticateAsync(Encoding encoding, ICredentials credentials, CancellationToken cancellationToken = default) =>
            Step("login", _script.LoginFaults.TryDequeue(out var fault) ? fault : null);

        // The sender ignores the result, which MailKit builds only from a real server's answer.
        public override async Task<SendResult> SendAsync(FormatOptions options, ISendRequest request, CancellationToken cancellationToken = default)
        {
            await Step("send", _script.SendFault);
            return null!;
        }

        public override Task DisconnectAsync(bool quit, CancellationToken cancellationToken = default) =>
            Step("disconnect", _script.DisconnectFault);

        private Task Step(string name, Exception? fault)
        {
            _script.Calls.Add(name);
            return fault is null ? Task.CompletedTask : Task.FromException(fault);
        }
    }
}
