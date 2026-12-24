using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Localization;

namespace RSipe.Client.Services;

/// <summary>
/// Reads the texts of <typeparamref name="T"/> from its .resx files. The resource class names
/// the files: <c>IStringLocalizer&lt;Strings&gt;</c> reads Strings.resx (English, the fallback)
/// and Strings.nl.resx. An unknown key gives the key itself. Our own class, because the package
/// Microsoft.Extensions.Localization makes the first download larger (docs/features/languages.md).
/// </summary>
public sealed class ResxLocalizer<T> : IStringLocalizer<T>
{
    private readonly ResourceManager _texts = new(typeof(T));

    public LocalizedString this[string name]
    {
        get
        {
            var text = _texts.GetString(name, CultureInfo.CurrentUICulture);
            return new LocalizedString(name, text ?? name, text is null);
        }
    }

    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var text = _texts.GetString(name, CultureInfo.CurrentUICulture);
            return new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, text ?? name, arguments), text is null);
        }
    }

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        throw new NotSupportedException("Nothing in the app reads every string of a resource class.");
}
