using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Where the keyboard focus goes on pages 2 and 3 of the editor (docs/features/recipe-editor.md). The client has no component
/// tests, so the markup is read as text here; the rules are tested in <c>ListFocusTests</c>. How it behaves in a browser
/// is checked on a running app.
/// </summary>
public sealed partial class EditorFocusTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    // A selector that names no id focuses nothing, without an error. IngredientForm.razor holds the ids of the line form.
    [Theory]
    [InlineData("Pages/Editor/EditIngredients.razor")]
    [InlineData("Pages/Editor/EditSteps.razor")]
    [InlineData("Components/VariationsEditor.razor")]
    [InlineData("Components/VariationSteps.razor")]
    public void EveryFocusTarget_IsAnIdInTheMarkup(string file)
    {
        var page = File.ReadAllText(Path.Combine(Client, file));
        var markup = page + File.ReadAllText(Path.Combine(Client, "Components", "IngredientForm.razor"));

        var targets = Selector().Matches(page).Select(match => match.Groups[1].Value).Distinct().ToList();

        Assert.NotEmpty(targets);
        foreach (var target in targets)
        {
            // "#line-{index}" is id="line-@number": the fixed start of the name. "#variation-{_kind}-" stands for the three kinds.
            var names = target.StartsWith("variation-{", StringComparison.Ordinal) ? ["variation-Replace-@", "variation-LeaveOut-@", "variation-Add-@"]
                : new[] { target.Contains('{', StringComparison.Ordinal) ? $"{target[..target.IndexOf('{', StringComparison.Ordinal)]}@" : $"{target}\"" };
            Assert.All(names, name => Assert.Contains($"id=\"{name}", markup, StringComparison.Ordinal));
        }
    }

    // After a refused save the focus goes to the first wrong field (js/app.js, pageFocus.firstInvalid), or the form puts it
    // there itself. Each row is a form and the line that does it.
    [Theory]
    [InlineData("Pages/Editor/EditorPage.cs", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/ContributedVariationPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Components/IngredientForm.razor", "await (_amountError is null ? _ingredientInput : _amountInput).FocusAsync();")]
    [InlineData("Components/SignInForm.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/GroupsPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/GroupPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/People.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/ImportPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Scanning/BarcodeScanner.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Scanning/ProductPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Components/IngredientAdminRow.razor", "PageFocus.FirstInvalid($\"[data-form=")]
    [InlineData("Components/RecipeRatingSection.razor", "PageFocus.FirstInvalid(\"[data-form=\\\"rating\\\"]\");")]
    [InlineData("Pages/IngredientsPage.razor", "PageFocus.FirstInvalid(\"[data-form=\\\"ingredient-new\\\"]\");")]
    [InlineData("Pages/SwapsPage.razor", "PageFocus.FirstInvalid();")]
    [InlineData("Pages/TranslationPage.razor", "PageFocus.FirstInvalid();")]
    public void ARefusedSave_FocusesTheWrongField(string file, string call)
    {
        Assert.Contains(call, File.ReadAllText(Path.Combine(Client, file)), StringComparison.Ordinal);
    }

    [Fact]
    public void ASectionWithoutAName_FocusesItsField()
    {
        Assert.Matches(@"if \(_noSectionName\)\s*\{\s*_focus = ""#new-section-name"";",
            File.ReadAllText(Path.Combine(Client, "Pages/Editor/EditIngredients.razor")));
    }

    [Fact]
    public void LoadNewest_WhenTheNoticeGoes_FocusesThePageTitle()
    {
        var notices = File.ReadAllText(Path.Combine(Client, "Components", "EditorNotices.razor"));
        var button = Assert.Single(notices.Split('\n'), line => line.Contains("@Text[\"LoadNewest\"]", StringComparison.Ordinal));

        Assert.Contains("data-focus-next=\"h1\"", button, StringComparison.Ordinal);
    }

    // In a string of C#: "#name", "#name-{value}" and the two of "#first-{value}, #second".
    [GeneratedRegex("""(?<=[" ])#([A-Za-z][\w-]*(\{[^}]*\})?)""")]
    private static partial Regex Selector();
}
