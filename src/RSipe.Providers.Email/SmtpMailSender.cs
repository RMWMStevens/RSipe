using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using RSipe.Lib.Mail;

namespace RSipe.Providers.Email;

/// <summary>
/// Sends each mail over its own SMTP connection with TLS from the first byte (port 465). RSipe sends
/// at most a few mails a day, so a connection that stays open would buy nothing.
/// </summary>
public sealed class SmtpMailSender(IOptions<SmtpMailOptions> options) : IMailSender
{
    public const string SenderName = "noreply | RSipe";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(SenderName, settings.From));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new TextPart("plain") { Text = mail.Body };

        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, SecureSocketOptions.SslOnConnect, cancellationToken);
            await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);
            await client.SendAsync(new SmtpSendRequest(message), cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        // The server's reply often names the address, so only the codes go on, without the
        // original exception.
        catch (SmtpCommandException exception)
        {
            throw new MailSendException($"The mail server refused the mail: {exception.ErrorCode}, SMTP status {(int)exception.StatusCode}.");
        }
        catch (SmtpProtocolException)
        {
            throw new MailSendException("The mail server broke off the SMTP conversation.");
        }
    }
}
