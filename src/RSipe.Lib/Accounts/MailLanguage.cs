namespace RSipe.Lib.Accounts;

/// <summary>The language of a mail. Stored as its number, so keep the numbers.</summary>
public enum MailLanguage
{
    En = 0,
    Nl = 1,
}

public static class MailLanguages
{
    /// <summary>
    /// Returns Dutch for a language tag that starts with "nl", and English for any other: the rule
    /// of <c>AppCultures.For</c>.
    /// </summary>
    public static MailLanguage From(string? language) =>
        language is not null && language.StartsWith("nl", StringComparison.OrdinalIgnoreCase) ? MailLanguage.Nl : MailLanguage.En;
}
