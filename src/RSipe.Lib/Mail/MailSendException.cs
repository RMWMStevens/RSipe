namespace RSipe.Lib.Mail;

/// <summary>
/// The mail server refused a mail. Its message holds only codes, never the server's own reply,
/// which often names the address: so the log stays free of addresses.
/// </summary>
public sealed class MailSendException : Exception
{
    public MailSendException()
    {
    }

    public MailSendException(string message)
        : base(message)
    {
    }

    public MailSendException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
