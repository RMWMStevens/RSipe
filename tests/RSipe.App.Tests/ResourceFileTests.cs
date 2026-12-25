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

    // The app says "Add a variation" (docs/features/variations.md): "Add your variation" stays out of every resource file.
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

    // The texts that name the code's length hold it once, as {0}, and no fixed length.
    [Theory]
    [InlineData("Strings.resx", "CodeSent")]
    [InlineData("Strings.resx", "CodeFormat")]
    [InlineData("Strings.nl.resx", "CodeSent")]
    [InlineData("Strings.nl.resx", "CodeFormat")]
    public void CodeLengthTexts_HoldTheLengthOnce_AndNoFixedLength(string file, string key)
    {
        var text = ResourceTexts.Read(file)[key];

        Assert.Equal(1, text.Split("{0}").Length - 1);
        Assert.DoesNotContain("6", text);
    }

    // The sign-in form fills the address into {1} and the minutes into {2}.
    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.nl.resx")]
    public void CodeSent_HoldsTheAddressAndTheMinutesOnce(string file)
    {
        var text = ResourceTexts.Read(file)["CodeSent"];

        Assert.Equal(1, text.Split("{1}").Length - 1);
        Assert.Equal(1, text.Split("{2}").Length - 1);
    }

    // One word for one thing: these words have another one in the app. A word after or before a hyphen ("e-mail") is another word.
    [Theory]
    [InlineData(DutchExtension, "variaties?|auteurs?|catalogus|optioneel|optionele|hooguit|maximaal|nog eens|beginscherm|mijden|mijdt")]
    [InlineData(Extension, "catalogues?|mails?")]
    public void NoText_UsesAWordTheAppHasAnotherWordFor(string extension, string words)
    {
        var files = Directory.EnumerateFiles(Path.Combine(Repository.Root(), "src"), "*" + Extension, SearchOption.AllDirectories)
            .Where(file => file.EndsWith(DutchExtension, StringComparison.OrdinalIgnoreCase) == (extension == DutchExtension))
            .ToList();
        var word = new Regex($@"(?<![\p{{L}}-])(?:{words})(?![\p{{L}}-])", RegexOptions.IgnoreCase);

        var found = files.SelectMany(file => XDocument.Load(file).Root!.Elements("data")
            .Where(data => word.IsMatch((string)data.Element("value")!))
            .Select(data => $"{Path.GetFileName(file)}: {(string)data.Attribute("name")!}"))
            .ToList();

        Assert.NotEmpty(files);
        Assert.True(found.Count == 0, string.Join(", ", found));
    }

    // The editor shows these after the recipe itself is saved, so each must say the recipe is saved.
    [Theory]
    [InlineData("Strings.resx", "PhotoRefused", "Recipe saved")]
    [InlineData("Strings.resx", "PhotoNotSent", "Recipe saved")]
    [InlineData("Strings.resx", "PhotoTooMany", "Recipe saved")]
    [InlineData("Strings.resx", "ProductPhotoNotLoaded", "Recipe saved")]
    [InlineData("Strings.nl.resx", "ProductPhotoNotLoaded", "Recept opgeslagen")]
    [InlineData("Strings.nl.resx", "PhotoRefused", "Recept opgeslagen")]
    [InlineData("Strings.nl.resx", "PhotoNotSent", "Recept opgeslagen")]
    [InlineData("Strings.nl.resx", "PhotoTooMany", "Recept opgeslagen")]
    public void PhotoMessagesAfterASave_SayTheRecipeIsSaved(string file, string key, string saved)
    {
        var text = ResourceTexts.Read(file)[key];

        Assert.Contains(saved, text);
    }

    // Each key of a `NameInSentence.Mark` call in a .razor or .cs file, with its resource file, in both languages.
    public static TheoryData<string, string> NameInSentenceKeys()
    {
        var data = new TheoryData<string, string>();
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var calls = Directory.EnumerateFiles(client, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".razor" or ".cs")
            .SelectMany(file => NameInSentenceCall().Matches(File.ReadAllText(file)))
            .SelectMany(call => new[] { call.Groups[2].Value, call.Groups[3].Value }
                .Where(key => key.Length > 0)
                .Select(key => (File: ResourceOf(call.Groups[1].Value), Key: key)))
            .Distinct();

        foreach (var (file, key) in calls)
        {
            data.Add(file + Extension, key);
            data.Add(file + DutchExtension, key);
        }

        return data;
    }

    // `Words` is the page's own localizer: of the pages that have one, only the week page marks a name with it.
    private static string ResourceOf(string localizer) => localizer switch
    {
        "Food" => "FoodStrings",
        "Words" => "WeekStrings",
        _ => "Strings",
    };

    // The second key is the other side of a `condition ? "A" : "B"`; other values may follow the mark.
    [GeneratedRegex(@"(Text|Food|Words)\[(?:[^\[\]""]*\?\s*)?""(\w+)""(?:\s*:\s*""(\w+)"")?, NameInSentence\.Mark[\],]")]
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
