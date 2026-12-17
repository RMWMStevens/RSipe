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

    // NameInSentence puts a name in the place of {0}, in a span of its own language (WCAG 3.1.2): it splits the text at
    // that one place. Used for the device's language on the Settings page and for a variation's name on the recipe page.
    [Theory]
    [InlineData("Strings.resx", "LanguageNow")]
    [InlineData("Strings.nl.resx", "LanguageNow")]
    [InlineData("Strings.resx", "VariationPrint")]
    [InlineData("Strings.nl.resx", "VariationPrint")]
    [InlineData("FoodStrings.resx", "ShownAs")]
    [InlineData("FoodStrings.nl.resx", "ShownAs")]
    public void NameInSentenceTexts_HaveExactlyOnePlaceholder(string file, string key)
    {
        var path = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file);
        var text = (string)XDocument.Load(path).Root!.Elements("data")
            .Single(data => (string)data.Attribute("name")! == key).Element("value")!;

        Assert.Equal(1, text.Split("{0}").Length - 1);
    }

    [Theory]
    [InlineData("Strings.resx", "SignInIntro")]
    [InlineData("Strings.resx", "CodeSentBefore")]
    [InlineData("Strings.resx", "CodeFormat")]
    [InlineData("Strings.nl.resx", "SignInIntro")]
    [InlineData("Strings.nl.resx", "CodeSentBefore")]
    [InlineData("Strings.nl.resx", "CodeFormat")]
    public void CodeLengthTexts_HaveExactlyOnePlaceholder_AndNoFixedLength(string file, string key)
    {
        var path = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file);
        var text = (string)XDocument.Load(path).Root!.Elements("data")
            .Single(data => (string)data.Attribute("name")! == key).Element("value")!;

        Assert.Equal(1, text.Split("{0}").Length - 1);
        Assert.DoesNotContain("6", text);
    }

    // The editor shows these after the recipe itself is saved, so each must say the recipe is saved.
    [Theory]
    [InlineData("Strings.resx", "PhotoRefused", "is saved")]
    [InlineData("Strings.resx", "PhotoNotSent", "is saved")]
    [InlineData("Strings.resx", "PhotoTooMany", "is saved")]
    [InlineData("Strings.nl.resx", "PhotoRefused", "is opgeslagen")]
    [InlineData("Strings.nl.resx", "PhotoNotSent", "is opgeslagen")]
    [InlineData("Strings.nl.resx", "PhotoTooMany", "is opgeslagen")]
    public void PhotoMessagesAfterASave_SayTheRecipeIsSaved(string file, string key, string saved)
    {
        var path = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file);
        var text = (string)XDocument.Load(path).Root!.Elements("data")
            .Single(data => (string)data.Attribute("name")! == key).Element("value")!;

        Assert.Contains(saved, text);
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
        {
            yield return $"{Relative(root, partner)} is missing the key {key}, which {Relative(root, file)} has";
        }
    }

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements("data")
            .Select(data => (string)data.Attribute("name")!)
            .ToHashSet(StringComparer.Ordinal);

    private static string Relative(string root, string file) =>
        Path.GetRelativePath(root, file).Replace('\\', '/');
}
