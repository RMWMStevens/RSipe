namespace RSipe.Lib.Mail;

/// <summary>
/// Sends mail. <c>RSipe.Providers.Email</c> sends it over SMTP; local runs write it to the log.
/// </summary>
public interface IMailSender
{
    /// <summary>
    /// Sends the mail, or throws when the mail server refuses it or can't be reached. A
    /// <see cref="MailSendException"/> holds no text from the mail server, which may name the address.
    /// </summary>
    Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken);
}
