using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using RSipe.Lib.Mail;

namespace RSipe.App.Tests.Support;

/// <summary>Keeps every mail instead of sending it, or throws when <see cref="Fail"/> is set.</summary>
public sealed partial class FakeMailSender : IMailSender
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private readonly ConcurrentQueue<OutgoingMail> _sent = new();

    public bool Fail { get; set; }

    public IReadOnlyList<OutgoingMail> Sent => [.. _sent];

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        if (Fail)
            throw new IOException("The test mail server refused the mail.");

        _sent.Enqueue(mail);
        return Task.CompletedTask;
    }

    /// <summary>Waits for the <paramref name="count"/>th mail to <paramref name="to"/>, which the background runner sends.</summary>
    public async Task<OutgoingMail> WaitForAsync(string to, int count = 1)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (DateTime.UtcNow < deadline)
        {
            var mails = _sent.Where(mail => mail.To == to).ToList();
            if (mails.Count >= count)
                return mails[count - 1];
            await Task.Delay(10);
        }

        throw new TimeoutException($"No mail number {count} to {to} within {WaitLimit.TotalSeconds} s.");
    }

    /// <summary>Returns the code in a code mail's subject.</summary>
    public static string CodeIn(OutgoingMail mail) => CodePattern().Match(mail.Subject).Value;

    [GeneratedRegex(@"^\d{6}")]
    private static partial Regex CodePattern();
}
