namespace RSipe.Lib.Mail;

/// <summary>A plain-text mail to one address.</summary>
public sealed record OutgoingMail(string To, string Subject, string Body);
