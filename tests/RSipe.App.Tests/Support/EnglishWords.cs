using System.Xml.Linq;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;

namespace RSipe.App.Tests.Support;

/// <summary>The shipped English texts, read from <c>Strings.resx</c>.</summary>
public sealed class EnglishWords : IStringLocalizer<Strings>
{
    private static readonly Dictionary<string, string> Texts = XDocument
        .Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", "Strings.resx")).Root!.Elements("data")
        .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);

    public LocalizedString this[string name] => new(name, Texts[name]);

    public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
