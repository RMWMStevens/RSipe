namespace RSipe.Lib.Mail;

/// <summary>A plain-text mail to one address.</summary>
public sealed record OutgoingMail(string To, string Subject, string Body);

/// <summary>
/// Sends mail. <c>RSipe.Providers.Email</c> sends it over SMTP; local runs write it to the log.
/// </summary>
public interface IMailSender
{
    /// <summary>Sends the mail, or throws when the mail server refuses it or can't be reached.</summary>
    Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken);
}
