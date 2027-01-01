using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
// attempt but never the server's text or a member's address. Every wait of the sender runs on a fake
// clock the test moves by hand, so a busy PC cannot fail these tests; real time only limits a test
// against hanging.
public sealed class SmtpMailSenderTests
{
    private const string Address = "mia@example.com";

    // Documentation addresses (RFC 3849 and RFC 5737): no real host answers to them.
    private static readonly IPAddress V6A = IPAddress.Parse("2001:db8::1");
    private static readonly IPAddress V6B = IPAddress.Parse("2001:db8::2");
    private static readonly IPAddress V4A = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress V4B = IPAddress.Parse("192.0.2.2");

    private static readonly OutgoingMail Mail = new(Address, "123456 is your RSipe code", "Hi Mia");

    // The times most tests pass to the sender; the budget tests pass their own.
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AddressTimeout = TimeSpan.FromMilliseconds(100);

    // Real time only limits a test against hanging; every wait of the sender runs on the fake clock.
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(60);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Send_AnAddressStaysSilent_TakesTheNextFamilyInTurnAndSends()
    {
        var script = new Script { Addresses = [V6A, V6B, V4A, V4B] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock);

        var send = sender.SendAsync(Mail, Token);
        // The first address stays silent; only the address timeout ends its wait.
        await WaitForSignalAsync(script.WaitStarted);
        clock.Advance(AddressTimeout);
        await send.WaitAsync(HangLimit, Token);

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
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock);

        var send = sender.SendAsync(Mail, Token);
        // Each try: the first address is refused at once, the second stays silent until the address timeout.
        for (var tryNumber = 0; tryNumber < 2; tryNumber++)
        {
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(AddressTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal([V4A, V4B, V4A, V4B], script.ConnectCalls);
        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Contains(logs.Lines, line => line.Contains("failed at the connect step", StringComparison.Ordinal) && line.Contains("the connection timed out", StringComparison.Ordinal) && line.Contains("socket error none", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains($"the address {V4A} failed after", StringComparison.Ordinal) && line.Contains("socket error ConnectionRefused", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_NoAddressAnswers_TheAddressesShareTheTryBudget()
    {
        // Four silent addresses at 200 ms each would take 800 ms per try on their own budgets. The
        // try's 300 ms is shared, so each try ends during the second address, having tried two.
        var stepTimeout = TimeSpan.FromMilliseconds(300);
        var addressTimeout = TimeSpan.FromMilliseconds(200);
        var script = new Script { Addresses = [V6A, V6B, V4A, V4B] };
        for (var i = 0; i < 8; i++)
        {
            script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        }
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock, stepTimeout: stepTimeout, addressTimeout: addressTimeout);

        var send = sender.SendAsync(Mail, Token);
        // Each try tries two addresses: the first wait ends at its own 200 ms, the second when the
        // try's 300 ms ends, which the second move of 200 ms brings about.
        for (var wait = 0; wait < 4; wait++)
        {
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(addressTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal([V6A, V4A, V6A, V4A], script.ConnectCalls);
        Assert.Equal(4, logs.Lines.Count(line => line.Contains("did not answer within 200 ms", StringComparison.Ordinal)));
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Send_TheLookupStalls_ItSharesTheTryBudget()
    {
        var stepTimeout = TimeSpan.FromMilliseconds(300);
        var script = new Script { LookupStalls = true };
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock, stepTimeout: stepTimeout);

        var send = sender.SendAsync(Mail, Token);
        // The lookup ignores its token, like a DNS lookup that hangs on Linux: only the try's budget
        // ends the wait, through the sender's WaitAsync.
        for (var tryNumber = 0; tryNumber < 2; tryNumber++)
        {
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(stepTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(["lookup", "lookup"], script.Calls);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step after 300 ms", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Send_TheTlsHandshakeStalls_ItEndsWithTheTryBudget()
    {
        // A silent address eats the address timeout, then the fake handshake never answers and waits
        // on the token the sender passes. Only the try's budget ends it, and the address already
        // shared that budget: the test moves the clock to the try's own end, not a fresh timeout
        // from the handshake, so a handshake with a budget of its own would end too late.
        var stepTimeout = TimeSpan.FromMilliseconds(300);
        var addressTimeout = TimeSpan.FromMilliseconds(100);
        var script = new Script { Addresses = [V4A, V4B], TlsStalls = true };
        for (var i = 0; i < 2; i++)
        {
            script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
            script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        }
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock, stepTimeout: stepTimeout, addressTimeout: addressTimeout);

        var send = sender.SendAsync(Mail, Token);
        for (var tryNumber = 0; tryNumber < 2; tryNumber++)
        {
            // The first address stays silent until the address timeout.
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(addressTimeout);
            // The second address connects and the handshake starts; the rest of the try's budget ends it.
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(stepTimeout - addressTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(["lookup", "connect", "connect", "tls", "lookup", "connect", "connect", "tls"], script.Calls);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step after 300 ms", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Send_ConnectTimesOutOnce_TriesAgainAndSends()
    {
        var script = new Script { Addresses = [V4A] };
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: true));
        script.ConnectOutcomes.Enqueue(new ConnectOutcome(Fault: null, Silent: false));
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock);

        var send = sender.SendAsync(Mail, Token);
        await WaitForSignalAsync(script.WaitStarted);
        clock.Advance(AddressTimeout);
        await send.WaitAsync(HangLimit, Token);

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
        var clock = new TestClock();
        var (sender, logs) = NewSender(script, clock);

        var send = sender.SendAsync(Mail, Token);
        for (var tryNumber = 0; tryNumber < 2; tryNumber++)
        {
            await WaitForSignalAsync(script.WaitStarted);
            clock.Advance(AddressTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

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

    // The log of the server showed a silent address, then a handshake that failed on the next one.
    [Fact]
    public async Task Send_TheTlsHandshakeFailsOnce_TriesAnotherAddressAndNamesTheFailedOne()
    {
        var script = new Script { Addresses = [V4A, V4B] };
        script.TlsFaults.Add(HandshakeFailure());
        var (sender, logs) = NewSender(script);

        await sender.SendAsync(Mail, Token);

        Assert.Equal([V4A, V4B], script.ConnectCalls);
        Assert.Contains(logs.Lines, line => line.Contains("attempt 1 of 2 failed at the connect step", StringComparison.Ordinal) && line.Contains($"(IP {V4A}): the TLS handshake failed", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("Mail sent on attempt 2 of 2", StringComparison.Ordinal) && line.Contains($"connect to {V4B} in", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_TheTlsHandshakeFailsTwiceWithOneAddress_ThrowsAfterTwoTries()
    {
        var script = new Script { Addresses = [V4A] };
        script.TlsFaults.Add(HandshakeFailure());
        script.TlsFaults.Add(HandshakeFailure());
        var (sender, _) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal([V4A, V4A], script.ConnectCalls);
        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 2 of 2).", exception.Message);
    }

    [Theory]
    [InlineData(SslPolicyErrors.RemoteCertificateNameMismatch)]
    [InlineData(SslPolicyErrors.RemoteCertificateNotAvailable)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors)]
    public async Task Send_TheCertificateIsWrong_IsRefusedAndNotTriedAgain(SslPolicyErrors errors)
    {
        var script = new Script { Addresses = [V4A, V4B], CertificateErrors = errors };
        script.TlsFaults.Add(HandshakeFailure());
        var (sender, logs) = NewSender(script);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.False(script.CertificateAccepted);
        Assert.Equal(["lookup", "connect", "tls"], script.Calls);
        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 1 of 2).", exception.Message);
        Assert.Contains(logs.Lines, line => line.Contains($"certificate errors {errors}", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(SslPolicyErrors.None, X509ChainStatusFlags.NoError, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.PartialChain, false)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.UntrustedRoot, true)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.Revoked, true)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors, X509ChainStatusFlags.NotTimeValid | X509ChainStatusFlags.OfflineRevocation, true)]
    [InlineData(SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch, X509ChainStatusFlags.OfflineRevocation, true)]
    public void CertificateCheck_IsWrong_OnlyWhenASecondTryGetsTheSameAnswer(SslPolicyErrors errors, X509ChainStatusFlags status, bool wrong) =>
        Assert.Equal(wrong, new SmtpMailSender.CertificateCheck(errors, status).IsWrong);

    // A handshake that a slow certificate download held up past the try's time: a second try could
    // end after Apache's 30 s.
    [Fact]
    public async Task Send_TheTlsHandshakeFailsAfterTheTrysTime_IsNotTriedAgain()
    {
        var clock = new TestClock();
        var script = new Script { Addresses = [V4A, V4B], DuringTls = () => clock.Advance(StepTimeout + TimeSpan.FromMilliseconds(1)) };
        script.TlsFaults.Add(HandshakeFailure());
        var (sender, _) = NewSender(script, clock);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token));

        Assert.Equal(["lookup", "connect", "tls"], script.Calls);
        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 1 of 2).", exception.Message);
    }

    private static SslHandshakeException HandshakeFailure() =>
        new("handshake", new System.Security.Authentication.AuthenticationException("certificate"));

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
    // when the try's budget ends, on each of the two tries.
    [Fact]
    public async Task Send_ServerNeverAnswers_FailsAfterTwoTimeouts_WithTheStepAndNoAddress()
    {
        using var server = new SilentServer();
        var clock = new TestClock();
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "127.0.0.1", Port = server.Port, User = "u", Password = "p", From = "noreply@example.com" };
        var stepTimeout = TimeSpan.FromMilliseconds(300);
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new NoSocketTimeoutClient(),
            Dns.GetHostAddressesAsync, SmtpMailSender.ConnectAddressAsync,
            stepTimeout, TimeSpan.FromMilliseconds(200), TimeSpan.Zero, clock);

        var send = sender.SendAsync(Mail, Token);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            // The connect goes through and the TLS handshake starts; the try's budget ends it.
            await server.WaitForHandshakeAsync();
            clock.Advance(stepTimeout);
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(2, server.Accepted);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step after 300 ms", StringComparison.Ordinal)));
        // The clock moves right after the first handshake byte, so a try can end with either cancel type.
        Assert.Contains(logs.Lines, line => line.Contains("(SslHandshakeException, innermost ", StringComparison.Ordinal) && line.Contains("CanceledException, socket error none)", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    // A silent address eats the address timeout and a real listener that never answers takes the TLS
    // handshake then: the handshake must end with the try, not after a fresh timeout of its own. The
    // test moves the clock by hand, so it proves the app's own times: the silent address ends at 2 s,
    // each try at 12 s, the whole mail at 25 s, with 2 connections.
    [Fact]
    public async Task Send_ASilentAddressThenASilentHandshake_TwoTriesShareTheTryBudget()
    {
        using var server = new SilentServer();
        var clock = new TestClock();
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "localhost", Port = server.Port, User = "u", Password = "p", From = "noreply@example.com" };
        var silentAddress = new SemaphoreSlim(0);
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new NoSocketTimeoutClient(),
            (host, cancellationToken) => Task.FromResult<IPAddress[]>([V6A, IPAddress.Loopback]),
            async (ip, port, cancellationToken) =>
            {
                if (ip.Equals(V6A))
                {
                    // A dead route: it never answers, and only the sender's budget ends the wait.
                    silentAddress.Release();
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                return await SmtpMailSender.ConnectAddressAsync(ip, port, cancellationToken);
            },
            SmtpMailSender.StepTimeout, SmtpMailSender.AddressTimeout, SmtpMailSender.RetryDelay, clock);
        var started = clock.GetTimestamp();

        var send = sender.SendAsync(Mail, Token);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            // The silent address is asked; the address timeout ends its wait.
            await WaitForSignalAsync(silentAddress);
            clock.Advance(SmtpMailSender.AddressTimeout);
            // The connect to the loopback address goes through and the TLS handshake starts; the rest
            // of the try's budget ends it.
            await server.WaitForHandshakeAsync();
            clock.Advance(SmtpMailSender.StepTimeout - SmtpMailSender.AddressTimeout);
            if (attempt == 1)
            {
                // The retry pause starts; only then may the clock move on.
                await ImportJobKit.WaitUntilAsync(() => clock.PendingTimers > 0, "the retry pause");
                clock.Advance(SmtpMailSender.RetryDelay);
            }
        }

        var exception = await Assert.ThrowsAsync<MailSendException>(() => send.WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the connection timed out (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(TimeSpan.FromSeconds(25), clock.GetElapsedTime(started));
        Assert.Equal(2, server.Accepted);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("failed at the connect step after 12000 ms", StringComparison.Ordinal)));
        Assert.Equal(2, logs.Lines.Count(line => line.Contains($"the address {V6A} did not answer within 2000 ms", StringComparison.Ordinal)));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("mia", StringComparison.OrdinalIgnoreCase));
    }

    // The real MailKit client and .NET's own handshake against a server that refuses it with a TLS
    // alert: nothing is wrong with a certificate, so the sender tries again.
    [Fact]
    public async Task Send_TheServerRefusesTheHandshake_TriesAgainAndNamesTheIp()
    {
        // A fatal handshake_failure alert.
        byte[] alert = [0x15, 0x03, 0x03, 0x00, 0x02, 0x02, 0x28];
        using var server = new AnsweringServer(async (stream, stop) =>
        {
            await stream.ReadAtLeastAsync(new byte[4096], 1, cancellationToken: stop);
            await stream.WriteAsync(alert, stop);
        });
        var (sender, logs) = NewLoopbackSender(server.Port);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token).WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 2 of 2).", exception.Message);
        Assert.Equal(2, server.Accepted);
        Assert.Equal(2, logs.Lines.Count(line => line.Contains("(IP 127.0.0.1): the TLS handshake failed", StringComparison.Ordinal) && line.Contains("certificate errors none", StringComparison.Ordinal)));
    }

    // The real client and .NET's own certificate check: a certificate nobody signed is refused, and
    // a second try would get the same one.
    [Fact]
    public async Task Send_TheCertificateIsSelfSigned_FailsAtOnceAndNamesTheError()
    {
        using var certificate = SelfSignedCertificate("localhost");
        using var server = new AnsweringServer(async (stream, stop) =>
        {
            await using var tls = new SslStream(stream);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, stop);
        });
        var (sender, logs) = NewLoopbackSender(server.Port);

        var exception = await Assert.ThrowsAsync<MailSendException>(() => sender.SendAsync(Mail, Token).WaitAsync(HangLimit, Token));

        Assert.Equal("The mail could not be sent: the TLS handshake failed (step connect, attempt 1 of 2).", exception.Message);
        Assert.Equal(1, server.Accepted);
        Assert.Contains(logs.Lines, line => line.Contains("certificate errors RemoteCertificateChainErrors", StringComparison.Ordinal) && line.Contains("UntrustedRoot", StringComparison.Ordinal));
    }

    private static (SmtpMailSender Sender, LogCapture Logs) NewLoopbackSender(int port)
    {
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "localhost", Port = port, User = "u", Password = "p", From = "noreply@example.com" };
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new SmtpClient(),
            (host, cancellationToken) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]), SmtpMailSender.ConnectAddressAsync,
            SmtpMailSender.StepTimeout, SmtpMailSender.AddressTimeout, TimeSpan.Zero, new TestClock());
        return (sender, logs);
    }

    private static X509Certificate2 SelfSignedCertificate(string host)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    // A local server that answers each connection the way the test says, and keeps it open.
    private sealed class AnsweringServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _accepted = [];
        private readonly Lock _gate = new();
        private readonly CancellationTokenSource _stop = new();
        private readonly Func<NetworkStream, CancellationToken, Task> _answer;

        public AnsweringServer(Func<NetworkStream, CancellationToken, Task> answer)
        {
            _answer = answer;
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }

        public int Accepted
        {
            get
            {
                lock (_gate)
                    return _accepted.Count;
            }
        }

        private async Task AcceptLoopAsync()
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_stop.Token);
                }
                catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
                {
                    return;
                }

                lock (_gate)
                {
                    _accepted.Add(client);
                }

                try
                {
                    await _answer(client.GetStream(), _stop.Token);
                }
                catch (Exception exception) when (exception is OperationCanceledException or IOException or System.Security.Authentication.AuthenticationException or ObjectDisposedException)
                {
                    // The client refused and closed, which is what the test is about.
                }
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            lock (_gate)
            {
                foreach (var client in _accepted)
                {
                    client.Dispose();
                }
            }
            _stop.Dispose();
        }
    }

    private static (SmtpMailSender Sender, LogCapture Logs) NewSender(Script script, TestClock? clock = null, TimeSpan? stepTimeout = null, TimeSpan? addressTimeout = null)
    {
        var logs = new LogCapture();
        var settings = new SmtpMailOptions { Host = "smtp.example.com", Port = 465, User = "u", Password = "p", From = "noreply@example.com" };
        var sender = new SmtpMailSender(Options.Create(settings), NewLogger(logs), () => new ScriptedClient(script),
            script.LookupAsync, script.ConnectAsync,
            stepTimeout ?? StepTimeout, addressTimeout ?? AddressTimeout, TimeSpan.Zero, clock ?? new TestClock());
        return (sender, logs);
    }

    private static ILogger<SmtpMailSender> NewLogger(LogCapture logs) =>
        LoggerFactory.Create(builder => builder.AddProvider(logs)).CreateLogger<SmtpMailSender>();

    // Waits for a fake to signal that it now waits on a timer of the sender, which the test ends by
    // moving the clock. Real time only limits the wait against hanging.
    private static async Task WaitForSignalAsync(SemaphoreSlim signal) =>
        Assert.True(await signal.WaitAsync(HangLimit, Token), "A wait of the sender did not start within a minute.");

    // A local server that accepts every connection and never answers. Reading one byte says the TLS
    // handshake has started; only a timer of the sender ends it.
    private sealed class SilentServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly SemaphoreSlim _handshakes = new(0);
        private readonly List<TcpClient> _accepted = [];
        private readonly Lock _gate = new();
        private readonly CancellationTokenSource _stop = new();

        public SilentServer()
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }

        public int Accepted
        {
            get
            {
                lock (_gate)
                    return _accepted.Count;
            }
        }

        public async Task WaitForHandshakeAsync() =>
            Assert.True(await _handshakes.WaitAsync(HangLimit, Token), "A TLS handshake did not start within a minute.");

        private async Task AcceptLoopAsync()
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_stop.Token);
                }
                catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
                {
                    return;
                }

                lock (_gate)
                {
                    _accepted.Add(client);
                }

                try
                {
                    var buffer = new byte[1];
                    if (await client.GetStream().ReadAsync(buffer, _stop.Token) > 0)
                    {
                        _handshakes.Release();
                    }
                }
                catch (Exception exception) when (exception is OperationCanceledException or IOException or SocketException or ObjectDisposedException)
                {
                    // A connection that closes before its first byte never started a handshake.
                }
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            lock (_gate)
            {
                foreach (var client in _accepted)
                {
                    client.Dispose();
                }
            }
            _stop.Dispose();
        }
    }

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

        // What the handshake tells the sender's certificate callback, and what the callback answers.
        public SslPolicyErrors? CertificateErrors { get; set; }

        public bool? CertificateAccepted { get; set; }

        public Action? DuringTls { get; set; }

        public Faults LookupFaults { get; } = new();

        public Queue<ConnectOutcome> ConnectOutcomes { get; } = new();

        public Faults TlsFaults { get; } = new();

        public Faults LoginFaults { get; } = new();

        public Exception? SendFault { get; set; }

        public Exception? DisconnectFault { get; set; }

        // Set to cancel a token during the connect call, for the tests that cancel mid-flow.
        public CancellationTokenSource? CancelOnConnect { get; set; }

        // Released each time a fake starts a wait that only a timer of the sender ends, so the test
        // can move the clock and end it.
        public SemaphoreSlim WaitStarted { get; } = new(0);

        public async Task<IPAddress[]> LookupAsync(string host, CancellationToken cancellationToken)
        {
            Calls.Add("lookup");
            if (LookupStalls)
            {
                // Ignores the token, like a DNS lookup that hangs on Linux: only the sender's WaitAsync
                // ends the wait, so the test fails without it.
                WaitStarted.Release();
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
                WaitStarted.Release();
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

    // The socket's own timeouts run in real time; without them only the try's budget ends the handshake.
    private sealed class NoSocketTimeoutClient : SmtpClient
    {
        public override Task ConnectAsync(Socket socket, string host, int port, SecureSocketOptions options, CancellationToken cancellationToken = default)
        {
            socket.ReceiveTimeout = 0;
            socket.SendTimeout = 0;
            return base.ConnectAsync(socket, host, port, options, cancellationToken);
        }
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
            if (_script.CertificateErrors is { } errors)
            {
                _script.CertificateAccepted = ServerCertificateValidationCallback!(this, null, null, errors);
            }
            _script.DuringTls?.Invoke();
            return Step("tls", _script.TlsFaults.TryDequeue(out var fault) ? fault : null);
        }

        // Never answers; only the token the sender passes ends the wait.
        private async Task Stall(string name, CancellationToken cancellationToken)
        {
            _script.Calls.Add(name);
            _script.WaitStarted.Release();
            await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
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
