#if DEVELOPMENT_TOOLS
using RSipe.Lib.Mail;

namespace RSipe.App.Login;

/// <summary>
/// For local runs without <c>Mail:Host</c>: writes each mail, code included, to the log instead of
/// sending it, so a local run can sign in. Only Development and Testing can register it, so the
/// server never logs a mail.
/// </summary>
public sealed class DevelopmentMailSender(ILogger<DevelopmentMailSender> logger) : IMailSender
{
    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        // pii-log-ok: Development and Testing only, with synthetic addresses; a local sign-in reads the code here.
        logger.LogInformation("Mail not sent (Development): to {To}, subject {Subject}\n{Body}", mail.To, mail.Subject, mail.Body);
        return Task.CompletedTask;
    }
}
#endif
