using System.Xml.Linq;

namespace RSipe.App.Tests.Support;

/// <summary>The texts of the client's <c>.resx</c> files, for tests that check them.</summary>
internal static class ResourceTexts
{
    /// <summary>Returns the texts of one file in <c>src/RSipe.Client/Resources</c> (such as <c>Strings.nl.resx</c>), by key.</summary>
    public static Dictionary<string, string> Read(string file) =>
        XDocument.Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file)).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);
}
