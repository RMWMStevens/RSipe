using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Rules that every page must keep, read from the source: the project has no component test host.
/// </summary>
public sealed partial class PageMarkupRulesTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    // The start counts on whichever page the app starts: a page that records nothing leaves it to the next one, far too late.
    [Fact]
    public void EveryPage_RecordsTheStartTime()
    {
        var files = Directory.GetFiles(Client, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Client, "*.razor", SearchOption.AllDirectories))
            .ToArray();

        // The source of a component: its markup, its partial files and the class it inherits.
        string SourceOf(string name)
        {
            var source = string.Concat(files
                .Where(file => Path.GetFileName(file).StartsWith(name + ".", StringComparison.Ordinal))
                .Select(File.ReadAllText));
            var parent = Inherits().Match(source);
            return parent.Success ? source + SourceOf(parent.Groups[1].Value) : source;
        }

        var pages = files.Where(file => file.EndsWith(".razor", StringComparison.Ordinal) && PageLine().IsMatch(File.ReadAllText(file))).ToArray();

        Assert.NotEmpty(pages);
        Assert.DoesNotContain(
            pages.Select(Path.GetFileNameWithoutExtension),
            name => !SourceOf(name!).Contains("RecordOnce()", StringComparison.Ordinal));
    }

    // Blazor drops the white space before an @if, so a bracket note there runs into the word before it without @(" ").
    [Fact]
    public void BracketNote_HasASpaceBeforeIt()
    {
        var notes = Directory.GetFiles(Client, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file).Select(line => (Name: Path.GetFileName(file), Line: line.Trim())))
            .Where(found => found.Line.Contains("<span class=\"note\">(", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(notes);
        Assert.DoesNotContain(notes, found => !found.Line.Contains("@(\" \")<span class=\"note\">(", StringComparison.Ordinal));
    }

    // On a string parameter, From="From" passes the word "From", not the property: it needs From="@From". It compiles,
    // and here it sent the recipe page's Back to a page named "From". The value also keeps its space before the next
    // attribute: From="@From"Recipe= glues the two into one malformed tag, which also compiles.
    [Fact]
    public void FromParameter_PassesTheValue_NotItsName()
    {
        var markup = Directory.GetFiles(Client, "*.razor", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();

        Assert.Contains(markup, page => page.Contains(" From=\"@From\"", StringComparison.Ordinal));
        Assert.DoesNotContain(markup, page => page.Contains(" From=\"From\"", StringComparison.Ordinal));
        Assert.DoesNotContain(markup, page => Regex.IsMatch(page, "\"@From\"[^\\s/>]", RegexOptions.CultureInvariant));
    }

    // Typed text lives in memory only: the class blocks the pull-to-refresh and the automatic app update.
    [Theory]
    [InlineData("ScanPage.razor")]
    [InlineData("ProductPage.razor")]
    public void ScanningPage_BlocksAReload(string page) =>
        Assert.Contains("<div class=\"page-top no-pull-refresh\">", File.ReadAllText(Path.Combine(Client, "Scanning", page)), StringComparison.Ordinal);

    // Food rules can hold health data, so the "Leave out" line of cooking mode stays off paper (docs/features/printing.md).
    [Fact]
    public void CookingLeaveOutLine_IsNotPrinted() =>
        Assert.Contains(
            "class=\"food-cook-leave-out no-print\"",
            File.ReadAllText(Path.Combine(Client, "Components", "CookingStepBody.razor")),
            StringComparison.Ordinal);

    // The Open Food Facts terms ask for the credit on every page that shows the data, on paper too. The product
    // credit is a button on screen, and print.css hides .button, so it shows the credit again as the plain link
    // it was (docs/features/printing.md).
    [Fact]
    public void ProductCredit_PrintsAsThePlainLinkItWas()
    {
        var credit = File.ReadAllText(Path.Combine(Client, "Scanning", "OpenFoodFactsCredit.razor"));
        var print = File.ReadAllText(Path.Combine(Client, "wwwroot", "css", "print.css"));

        Assert.Contains("class=\"@(Photo ? null : \"button button-outline\")\"", credit, StringComparison.Ordinal);
        Assert.Matches(@"\.photo-credit a\.button \{[^}]*display: inline-flex !important;", print);
    }

    // The session ends before the page leaves, so Home shows the sign-in form and not the member's data.
    [Fact]
    public void ImportJobPage_OnSignedOut_EndsTheSessionBeforeItLeaves()
    {
        var page = File.ReadAllText(Path.Combine(Client, "Pages", "ImportJobPage.razor"));
        var ended = page.IndexOf("await Account.SessionEndedAsync();", StringComparison.Ordinal);
        var left = page.IndexOf("Navigation.BackOrTo(\"\")", StringComparison.Ordinal);

        Assert.True(ended >= 0 && left > ended);
    }

    // Back to another editor page during a send keeps the editor's recipe: its photos and publish still go.
    [Fact]
    public void SaveAsync_EditorStillHoldsTheRecipe_GoesOnAfterTheSend()
    {
        var page = File.ReadAllText(Path.Combine(Client, "Pages", "Editor", "EditorPage.cs"));

        Assert.Matches(@"await Outbox\.SendAsync\(CurrentId\(draft\) \?\? kept\);\s+(//.*\s+)*if \(!PhotoCurrent\(draft, Editor\.Dish, photoGeneration\)\)\s+return false;", page);
        Assert.Contains("return photosDone && Editor.HoldsDraft(draft);", page, StringComparison.Ordinal);
    }

    // A page the member left must not pull them back.
    [Theory]
    [InlineData("EditBasics.razor", @"if \(Closed\)\s+return;\s+(//.*\s+)*if \(isNew\)")]
    [InlineData("EditIngredients.razor", @"if \(Closed\)\s+return;\s+GoTo\(""/edit/steps""\)")]
    [InlineData("EditSteps.razor", @"SaveAsync\(toPublish: false\)\)\s+\{\s+(//.*\s+)*if \(!Closed\)")]
    public void EditorPage_LeftDuringASave_DoesNotNavigate(string page, string guard) =>
        Assert.Matches(guard, File.ReadAllText(Path.Combine(Client, "Pages", "Editor", page)));

    // PickedAsync puts the focus on the back button after the conflict choice.
    [Theory]
    [InlineData("EditBasics.razor")]
    [InlineData("EditIngredients.razor")]
    [InlineData("EditSteps.razor")]
    public void EditorPage_AfterTheConflictChoice_HasABackButtonToFocus(string page) =>
        Assert.Contains("@ref=\"BackButton\"", File.ReadAllText(Path.Combine(Client, "Pages", "Editor", page)), StringComparison.Ordinal);

    [Fact]
    public void RecipePage_AfterTheConflictChoice_FocusesTheTitle() =>
        Assert.Matches(
            @"Task PickedAsync\(bool keptMine\)\s+\{[^}]*await FocusTitleAsync\(\);",
            File.ReadAllText(Path.Combine(Client, "Pages", "RecipePage.State.cs")));

    [Fact]
    public void TypePicker_PickFromOutsideOnTheThirdLine_OpensIt() =>
        Assert.Matches(
            @"if \(HasPickedBeyond\(_fit, Value & ~_shown\)\)\s+\{\s+_showAll = true;",
            File.ReadAllText(Path.Combine(Client, "Components", "TypePicker.razor")));

    [GeneratedRegex("^@page ", RegexOptions.Multiline)]
    private static partial Regex PageLine();

    [GeneratedRegex(@"^@inherits (\w+)", RegexOptions.Multiline)]
    private static partial Regex Inherits();
}
