using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.Lib.Accounts;
using RSipe.Providers.Email;

namespace RSipe.App.Tests;

// Unit tests of the login's parts: the code generator (R3), the mails (R12, R14), the limits (R5).
public sealed class LoginPartsTests
{
    [Fact]
    public void NewCode_IsSixDigits_AndVaries()
    {
        var codes = Enumerable.Range(0, 2000).Select(_ => Secrets.NewCode()).ToList();

        Assert.All(codes, code => Assert.Matches(@"^\d{6}$", code));
        Assert.True(codes.Distinct().Count() > 1990, "2000 random codes out of a million should hardly repeat.");
        Assert.Contains(codes, code => code[0] == '0');
    }

    [Fact]
    public void NewToken_Is32RandomBytesInBase64Url()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => Secrets.NewToken()).ToList();

        Assert.All(tokens, token => Assert.Matches("^[A-Za-z0-9_-]{43}$", token));
        Assert.Equal(100, tokens.Distinct().Count());
    }

    [Theory]
    [InlineData(MailLanguage.En, "482913 is your RSipe code", "Hi Mia,", "Your code to sign in to RSipe is 482913.")]
    [InlineData(MailLanguage.Nl, "482913 is je RSipe-code", "Hoi Mia,", "Je code om in te loggen bij RSipe is 482913.")]
    public void CodeMail_InBothLanguages(MailLanguage language, string subject, string greeting, string line)
    {
        var mail = LoginMails.Code(language, "mia@example.com", "Mia", "482913");

        Assert.Equal(("mia@example.com", subject), (mail.To, mail.Subject));
        Assert.StartsWith(greeting, mail.Body, StringComparison.Ordinal);
        Assert.Contains(line, mail.Body, StringComparison.Ordinal);
        Assert.Contains("10", mail.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MailLanguage.En, "Roel invites you to RSipe", "Hi Ans,", "1. Open https://rsipe.com on your phone and install the app.", "2. Sign in with this email address: ans@example.com.")]
    [InlineData(MailLanguage.Nl, "Roel nodigt je uit voor RSipe", "Hoi Ans,", "1. Open https://rsipe.com op je telefoon en installeer de app.", "2. Log in met dit e-mailadres: ans@example.com.")]
    public void InviteMail_InBothLanguages(MailLanguage language, string subject, string greeting, string install, string signIn)
    {
        var mail = LoginMails.Invite(language, "ans@example.com", "Ans", "Roel", "https://rsipe.com");

        Assert.Equal(subject, mail.Subject);
        Assert.StartsWith(greeting, mail.Body, StringComparison.Ordinal);
        Assert.Contains(install, mail.Body, StringComparison.Ordinal);
        Assert.Contains(signIn, mail.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryMailLanguage_HasItsOwnText()
    {
        var languages = Enum.GetValues<MailLanguage>();

        Assert.Equal(languages.Length, languages.Select(language => LoginMails.Code(language, "a@example.com", "A", "123456").Subject).Distinct().Count());
        Assert.Equal(languages.Length, languages.Select(language => LoginMails.Invite(language, "a@example.com", "A", "B", "https://rsipe.com").Subject).Distinct().Count());
    }

    [Fact]
    public void RequestLimits_CountsInASlidingWindow()
    {
        var clock = new TestClock();
        var limits = new RequestLimits(clock);

        Assert.Null(limits.TryCount("a", 2, TimeSpan.FromHours(1)));
        clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Null(limits.TryCount("a", 2, TimeSpan.FromHours(1)));
        Assert.Equal(TimeSpan.FromMinutes(30), limits.TryCount("a", 2, TimeSpan.FromHours(1)));
        Assert.Null(limits.TryCount("b", 2, TimeSpan.FromHours(1)));

        clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Null(limits.TryCount("a", 2, TimeSpan.FromHours(1)));
    }

    // The clean-up runs on a call with a window of a minute: it must not drop the key of an hourly limit that is still counting.
    [Fact]
    public void RequestLimits_CleanUpOnAShortWindowCall_KeepsAKeyOfAnHourlyLimit()
    {
        var clock = new TestClock();
        var limits = new RequestLimits(clock);
        Assert.Null(limits.TryCount("verify:a", 1, TimeSpan.FromHours(1)));
        clock.Advance(TimeSpan.FromMinutes(30));
        // More than 10,000 keys build up, so one of these calls cleans up. Each has a window of a minute.
        for (var key = 0; key <= 10_001; key++)
        {
            Assert.Null(limits.TryCount($"product:{key}", 1, TimeSpan.FromMinutes(1)));
        }

        Assert.Equal(TimeSpan.FromMinutes(30), limits.WaitFor("verify:a", 1, TimeSpan.FromHours(1)));
    }

    [Fact]
    public void RequestLimits_CleanUpAfterHours_KeepsAKeyOfADailyLimit()
    {
        var clock = new TestClock();
        var limits = new RequestLimits(clock);
        Assert.Null(limits.TryCount("code:a", 1, TimeSpan.FromDays(1)));
        clock.Advance(TimeSpan.FromHours(23));
        // More than 10,000 keys build up, so one of these calls cleans up.
        for (var key = 0; key <= 10_001; key++)
        {
            Assert.Null(limits.TryCount($"product:{key}", 1, TimeSpan.FromMinutes(1)));
        }

        Assert.Equal(TimeSpan.FromHours(1), limits.WaitFor("code:a", 1, TimeSpan.FromDays(1)));
    }

    [Fact]
    public void MailSettings_NameWhatIsMissing()
    {
        var settings = new SmtpMailOptions { Host = "smtp.example.com", From = "rsipe@example.com" };

        Assert.Equal(["Mail:User", "Mail:Password"], settings.Missing());
        Assert.Equal(465, settings.Port);
    }

    [Theory]
    [InlineData("mia@example.com", true)]
    [InlineData("m@e.nl", true)]
    [InlineData("mia@example", false)]
    [InlineData("mia@@example.com", false)]
    [InlineData("mia example@example.com", false)]
    [InlineData("@example.com", false)]
    [InlineData("mia@.com", false)]
    [InlineData("mia@example.", false)]
    [InlineData(null, false)]
    public void EmailAddress_IsValid(string? address, bool valid) => Assert.Equal(valid, EmailAddress.IsValid(address));
}
