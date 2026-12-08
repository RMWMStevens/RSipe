using RSipe.Lib.Globalization;

namespace RSipe.Lib.Accounts;

public static class MailLanguages
{
    /// <summary>Returns the mail language of a language tag, by the rule of <see cref="AppCultures.IsDutch"/>.</summary>
    public static MailLanguage From(string? language) => AppCultures.IsDutch(language) ? MailLanguage.Nl : MailLanguage.En;
}
