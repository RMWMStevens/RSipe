using System.Text.RegularExpressions;
using System.Xml.Linq;
using RSipe.App.Tests.Support;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Tests;

/// <summary>
/// Every resource file under <c>src/</c> has a Dutch and an English version with the same keys.
/// Without this test, a key that is missing from the Dutch file quietly shows the English text.
/// </summary>
public sealed partial class ResourceFileTests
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

    // The rename of "Add your variation" to "Add a variation" (docs/features/variations.md): the old words stay out of
    // every resource file, so no page shows them again.
    [Fact]
    public void NoResourceFile_HoldsTheOldVariationAddWords()
    {
        var files = Directory.EnumerateFiles(Path.Combine(Repository.Root(), "src"), "*" + Extension, SearchOption.AllDirectories);

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Add your variation", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Voeg je variant toe", text, StringComparison.Ordinal);
        }
    }

    // NameInSentence puts a name in the place of {0}, in a span of its own language (WCAG 3.1.2): it splits the text at
    // that one place. The keys come from the pages: each `Text["Key", NameInSentence.Mark]` or `Food[...]` call.
    [Theory]
    [MemberData(nameof(NameInSentenceKeys))]
    public void NameInSentenceTexts_HaveExactlyOnePlaceholder(string file, string key)
    {
        var text = ResourceTexts.Read(file)[key];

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
        var text = ResourceTexts.Read(file)[key];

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
        var text = ResourceTexts.Read(file)[key];

        Assert.Contains(saved, text);
    }

    // Each key of a `NameInSentence.Mark` call in a .razor file, with its resource file, in both languages.
    public static TheoryData<string, string> NameInSentenceKeys()
    {
        var data = new TheoryData<string, string>();
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var calls = Directory.EnumerateFiles(client, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => NameInSentenceCall().Matches(File.ReadAllText(file)))
            .Select(call => (File: call.Groups[1].Value == "Food" ? "FoodStrings" : "Strings", Key: call.Groups[2].Value))
            .Distinct();

        foreach (var (file, key) in calls)
        {
            data.Add(file + Extension, key);
            data.Add(file + DutchExtension, key);
        }

        return data;
    }

    [GeneratedRegex(@"(Text|Food)\[""(\w+)"", NameInSentence\.Mark\]")]
    private static partial Regex NameInSentenceCall();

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
