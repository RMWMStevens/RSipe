using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the loading look (docs/features/loading.md). The client has no component tests, so the markup is read as text.
/// </summary>
public sealed partial class LoadingTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    // R4: no page shows a bare "Loading…" text. The word is the shared component's screen reader text, and only there.
    [Fact]
    public void LoadingWord_IsOnlyInTheSharedComponent()
    {
        var offenders = Directory.EnumerateFiles(Client, "*.razor", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) != "Loading.razor")
            .Where(file => BareLoading().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Repository.Root(), file).Replace('\\', '/'))
            .ToList();

        Assert.True(offenders.Count == 0, $"These files use the \"Loading\" text: {string.Join(", ", offenders)}. Use <Loading /> instead.");
    }

    // R6: the shapes are hidden from a screen reader, one status text says what loads, and the region says it is busy.
    [Fact]
    public void LoadingComponent_HidesTheShapes_AndSaysWhatLoads()
    {
        var markup = File.ReadAllText(Path.Combine(Client, "Components", "Loading.razor"));

        Assert.Contains("aria-busy=\"true\"", markup, StringComparison.Ordinal);
        Assert.Contains("role=\"status\"", markup, StringComparison.Ordinal);
        Assert.Contains("class=\"loading-shapes\" aria-hidden=\"true\"", markup, StringComparison.Ordinal);
        Assert.Single(StatusRole().Matches(markup));
        // The words are outside the busy block: a screen reader may hold back what changes inside it.
        Assert.True(markup.IndexOf("role=\"status\"", StringComparison.Ordinal) < markup.IndexOf("aria-busy", StringComparison.Ordinal));
    }

    // The recipe page's known parts keep the loaded page's places: the photo's small copy is drawn only with Blur, and the source line has a shape.
    [Fact]
    public void RecipePhoto_DrawsTheBlurredCopyOnlyWithBlur_AndUntilTheFullPhotoLoaded()
    {
        var markup = File.ReadAllText(Path.Combine(Client, "Components", "RecipePhoto.razor"));

        Assert.Contains("@if (Blur && !_drawn)", markup, StringComparison.Ordinal);
        Assert.Contains("@onload=\"() => _drawn = true\"", markup, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeLoading_HoldsThePlaceOfTheRatingAndSourceLine_AndBlursTheKnownPhoto()
    {
        var markup = File.ReadAllText(Path.Combine(Client, "Components", "RecipeLoading.razor"));

        var row = markup.IndexOf("<div class=\"recipe-title-row\">", StringComparison.Ordinal);
        var title = markup.IndexOf("<RecipeTitle", StringComparison.Ordinal);
        var rating = markup.IndexOf("<span class=\"loading-shape loading-rating\" aria-hidden=\"true\"></span>", StringComparison.Ordinal);
        var photo = markup.IndexOf("<RecipePhoto", StringComparison.Ordinal);
        Assert.True(row > 0 && title > row && rating > title && photo > rating);
        Assert.Contains("@if (!Known.IsDraft)", markup[row..rating], StringComparison.Ordinal);
        Assert.Contains("loading-source", markup, StringComparison.Ordinal);
        Assert.Contains("Blur=\"true\"", markup, StringComparison.Ordinal);

        var css = File.ReadAllText(Path.Combine(Client, "wwwroot", "css", "page-top-and-buttons.css"));
        var ratingRule = Regex.Match(css, @"\.loading-rating\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        Assert.Contains("align-self: flex-start;", ratingRule, StringComparison.Ordinal);
        Assert.Contains("width: 6rem;", ratingRule, StringComparison.Ordinal);
        Assert.Contains("height: 2.75rem;", ratingRule, StringComparison.Ordinal);
        Assert.Contains("border-radius: var(--radius-pill);", ratingRule, StringComparison.Ordinal);

        var wide = File.ReadAllText(Path.Combine(Client, "wwwroot", "css", "wide-layout.css"));
        var wideRule = Regex.Match(wide, @"\.recipe-title-row \.loading-rating\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        Assert.Contains("flex: none;", wideRule, StringComparison.Ordinal);
        Assert.Contains("margin-left: auto;", wideRule, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Strings.resx", "LoadingRecipe")]
    [InlineData("Strings.nl.resx", "LoadingRecipe")]
    [InlineData("Strings.resx", "LoadingRecipes")]
    [InlineData("Strings.nl.resx", "LoadingRecipes")]
    [InlineData("ImportStrings.resx", "ImportReading")]
    [InlineData("ImportStrings.nl.resx", "ImportReading")]
    public void LoadingTexts_ExistInBothLanguages(string file, string key)
    {
        Assert.False(string.IsNullOrWhiteSpace(ResourceTexts.Read(file)[key]));
    }

    // R11: the import page draws the pan of the start screen. index.html is static, so the pan is written twice: this keeps both the same.
    [Fact]
    public void StirringPan_IsTheSameDrawingAsTheStartShell()
    {
        var shell = File.ReadAllText(Path.Combine(Client, "wwwroot", "index.html"));
        var fromShell = shell[shell.IndexOf("<div class=\"start-animation\"", StringComparison.Ordinal)..shell.IndexOf("<p class=\"start-caption", StringComparison.Ordinal)];
        var component = File.ReadAllText(Path.Combine(Client, "Components", "StirringPan.razor"));
        var fromComponent = component[component.IndexOf("<div class=\"start-animation\"", StringComparison.Ordinal)..];

        Assert.Equal(Normal(fromShell), Normal(fromComponent));
    }

    // The text without comments, the space between tags and the runs of white space.
    private static string Normal(string markup)
    {
        var text = Comment().Replace(markup, "");
        text = Between().Replace(text, "><");
        return White().Replace(text, " ").Trim();
    }

    [GeneratedRegex(@"\[""Loading""\]")]
    private static partial Regex BareLoading();

    [GeneratedRegex(@"role=""status""")]
    private static partial Regex StatusRole();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@">\s+<")]
    private static partial Regex Between();

    [GeneratedRegex(@"\s+")]
    private static partial Regex White();
}
