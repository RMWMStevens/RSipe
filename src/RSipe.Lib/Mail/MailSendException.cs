namespace RSipe.Lib.Mail;

/// <summary>
/// A mail could not be sent. Its message says what failed (and at which step and try), never the
/// server's own reply, which often names the address: so the log stays free of addresses.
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
