using System.Xml.Linq;
using RSipe.App.Tests.Support;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Tests;

/// <summary>
/// Every resource file under <c>src/</c> has a Dutch and an English version with the same keys.
/// Without this test, a key that is missing from the Dutch file quietly shows the English text.
/// </summary>
public sealed class ResourceFileTests
{
    private const string Extension = ".resx";
    private const string DutchExtension = ".nl.resx";

    [Fact]
    public void ResourceFiles_EachHasItsPartnerWithTheSameKeys()
    {
        var root = Repository.Root();
        var files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*" + Extension, SearchOption.AllDirectories).ToList();

        var problems = files.SelectMany(file => Problems(root, file)).ToList();

        Assert.NotEmpty(files);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void ShopSectionKeys_EverySupermarketSection_HasAHeadingInBothLanguages()
    {
        var folder = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources");
        var english = Keys(Path.Combine(folder, "Strings.resx"));
        var dutch = Keys(Path.Combine(folder, "Strings.nl.resx"));

        foreach (var section in Enum.GetValues<SupermarketSection>())
        {
            Assert.Contains($"ShopSection{section}", english);
            Assert.Contains($"ShopSection{section}", dutch);
        }
    }

    // Each file reports the keys its partner lacks, so a key missing from either side shows once.
    private static IEnumerable<string> Problems(string root, string file)
    {
        var partner = file.EndsWith(DutchExtension, StringComparison.OrdinalIgnoreCase)
            ? file[..^DutchExtension.Length] + Extension
            : file[..^Extension.Length] + DutchExtension;

        if (!File.Exists(partner))
        {
            yield return $"{Relative(root, file)} has no {Relative(root, partner)}";
            yield break;
        }

        var partnerKeys = Keys(partner);
        foreach (var key in Keys(file).Where(key => !partnerKeys.Contains(key)))
            yield return $"{Relative(root, partner)} is missing the key {key}, which {Relative(root, file)} has";
    }

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .Select(data => (string)data.Attribute("name")!)
            .ToHashSet(StringComparer.Ordinal);

    private static string Relative(string root, string file) =>
        Path.GetRelativePath(root, file).Replace('\\', '/');
}
