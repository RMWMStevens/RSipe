using System.Xml.Linq;

namespace RSipe.App.Tests.Support;

/// <summary>The texts of the client's <c>.resx</c> files, for tests that check them.</summary>
internal static class ResourceTexts
{
    /// <summary>Returns the texts of one file in the client's <c>src/RSipe.Client</c> (such as <c>Strings.nl.resx</c> in <c>Resources</c>), by key.</summary>
    public static Dictionary<string, string> Read(string file, string folder = "Resources") =>
        XDocument.Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", folder, file)).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);
}
