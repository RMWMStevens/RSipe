using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Cooked button's markup (docs/features/cooked-meals.md). The client has no component tests, so the
/// markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class CookedMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path])).ReplaceLineEndings("\n");

    [Fact]
    public void RecipePage_CookedIsBesideStart_AlsoWithoutSteps()
    {
        var page = Text("Pages", "RecipePage.razor");
        var actions = Text("Components", "RecipeCookActions.razor");

        var group = actions.IndexOf("<div class=\"cook-actions no-print\">", StringComparison.Ordinal);
        var start = actions.IndexOf("cook-start", StringComparison.Ordinal);
        var cooked = actions.IndexOf("<CookedButton", StringComparison.Ordinal);
        Assert.True(group >= 0 && start > group && cooked > start);

        // The steps guard holds Start only: a recipe without steps has the Cooked button too.
        var guard = actions.IndexOf("@if (Steps > 0)", StringComparison.Ordinal);
        var guardEnd = actions.IndexOf("\n    }", guard, StringComparison.Ordinal);
        var body = actions[guard..guardEnd];
        Assert.Contains("cook-start", body, StringComparison.Ordinal);
        Assert.DoesNotContain("CookedButton", body, StringComparison.Ordinal);

        // A recipe only on this device has no server row to mark. The page renders this pair once, in the phone row or wide column.
        Assert.Contains("@if (Recipe.Id > 0)", actions, StringComparison.Ordinal);
        Assert.Contains("@if (!Wide.IsWide)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("SuppressOfflineReason", actions, StringComparison.Ordinal);
        Assert.Contains("OfflineReasonId=\"@(Wide ? \"wide-actions-offline\" : null)\"", actions, StringComparison.Ordinal);
    }

    [Fact]
    public void CookingMode_CookedIsTheBlueButton_FinishTheGreyOne_AndASaveFinishesToo()
    {
        var nav = Text("Components", "CookingNav.razor");
        var end = nav[nav.IndexOf("default:", StringComparison.Ordinal)..];

        Assert.Contains("class=\"button button-outline\" @onclick=\"OnFinish\"", end, StringComparison.Ordinal);
        Assert.Contains("<CookedButton", end, StringComparison.Ordinal);
        Assert.Contains("Primary", end, StringComparison.Ordinal);

        // A recipe only on this device has no server row to mark: no Cooked, and Finish the blue one.
        Assert.Contains("@if (RecipeId > 0)", end, StringComparison.Ordinal);
        Assert.Contains("class=\"button button-primary\" @onclick=\"OnFinish\"", end, StringComparison.Ordinal);

        // No finish while the member has the sheet open again: the first answer would take the new sheet with it.
        Assert.Contains("KeepNewerSheet OnSaved=\"OnCookedSaved\"", end, StringComparison.Ordinal);
        Assert.Contains("if (!(KeepNewerSheet && _open))", Text("Components", "CookedButton.razor"), StringComparison.Ordinal);

        var page = Text("Pages", "CookingPage.razor");
        // The save finishes only while the cook is still on the page's "All steps": a late answer moves nobody.
        Assert.Contains("if (_disposed || _screen.Kind != CookingScreenKind.Overview)\n            return;\n\n        Finish();", page, StringComparison.Ordinal);
    }

    [Fact]
    public void WeekRow_TheMarkWhenMarked_TheButtonOnACookingDayOfTheLast7()
    {
        var row = Text("Components", "WeekMealRow.razor");

        Assert.Contains("@if (meal.MarkedCooked)", row, StringComparison.Ordinal);
        Assert.Contains("class=\"cooked-mark\"", row, StringComparison.Ordinal);
        Assert.Contains("CookedRules.EarliestPick", row, StringComparison.Ordinal);
        Assert.Contains("Day=\"@meal.Day\"", row, StringComparison.Ordinal);
        // The plan's people: the group of the meal, or only the member for an own plan.
        Assert.Contains("meal.GroupId is { } group ? EatingPick.Group(group) : EatingPick.OnlyMe", row, StringComparison.Ordinal);
        // A save reads the plan again through the row's own callback, with no wrapper in between. An Undo reaches the
        // page from the API, also when the save was made on another page.
        Assert.Contains("OnSaved=\"OnCookedChanged\"", row, StringComparison.Ordinal);
        var week = Text("Pages", "WeekPage.razor");
        Assert.Contains("Cooked.Undone += OnCookedUndone;", week, StringComparison.Ordinal);
        Assert.Contains("Cooked.Undone -= OnCookedUndone;", week, StringComparison.Ordinal);
        // The meal id keys the button's ids, so two rows of one recipe on one day still differ.
        Assert.Contains("MealId=\"@meal.Id\"", row, StringComparison.Ordinal);
    }

    [Fact]
    public void WeekRow_TheButtonNamesItsMeal_StartingWithTheVisibleWord()
    {
        var row = Text("Components", "WeekMealRow.razor");
        var button = Text("Components", "CookedButton.razor");

        // Each row's button is heard as "Cooked" only; the accessible name names the meal and starts with the visible
        // word (WCAG 2.5.3), as the pencil beside it does.
        Assert.Contains("AccessibleName=\"@CookedWords[\"CookedNamed\", Recipe!.Name]\"", row, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@AccessibleName\"", button, StringComparison.Ordinal);
        foreach (var file in new[] { "CookedStrings.resx", "CookedStrings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            Assert.StartsWith(texts["Cooked"], texts["CookedNamed"].Replace("{0}", "Sam"), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Sheet_WhoAteAndTheDayOfTheLast7_WithTheReasonWhenNobodyIsTicked()
    {
        var button = Text("Components", "CookedButton.razor");

        Assert.Contains("@Words[\"WhoAte\"]", button, StringComparison.Ordinal);
        Assert.Contains("Enumerable.Range(0, CookedRules.PickDays)", button, StringComparison.Ordinal);
        // The day buttons show the day of the month, as the meal form does, not the count of days since year 1.
        Assert.Contains("<b aria-hidden=\"true\">@day.Day</b>", button, StringComparison.Ordinal);
        Assert.Contains("@Words[\"KeptLine\"]", button, StringComparison.Ordinal);
        // A person whose switch is off is named, not offered as a box; the member reads a "you" text about themselves.
        Assert.Contains("@Words[\"NotKept\", person.Name]", button, StringComparison.Ordinal);
        Assert.Contains("@Words[\"NotKeptYou\"]", button, StringComparison.Ordinal);
        // Nobody ticked: Save is off and says why; when no one keeps what they ate, the reason says that instead.
        Assert.Contains("_ticked.Count == 0", button, StringComparison.Ordinal);
        Assert.Contains("Words[\"NoneTicked\"]", button, StringComparison.Ordinal);
        Assert.Contains("Words[\"NoneKeep\"]", button, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"@SaveOffNote\"", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_SaysForHowManyPeople_WithUndoForTheRowsItAdded()
    {
        var button = Text("Components", "CookedButton.razor");

        Assert.Contains("Words[\"SaidSavedMany\", count]", button, StringComparison.Ordinal);
        Assert.Contains("if (saved.Added.Count > 0 || saved.Taken is not null)", button, StringComparison.Ordinal);
        Assert.Contains("Button = Text[\"Undo\"], Pressed = () => _ = UndoAsync(saved.Added, saved.Taken)", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Offline_TheButtonAndSaveAreOffWithTheReason()
    {
        var button = Text("Components", "CookedButton.razor");

        Assert.Contains("aria-disabled=\"@(Api.IsUnreachable ? \"true\" : null)\"", button, StringComparison.Ordinal);
        Assert.Contains("@Text[\"NeedsConnection\"]", button, StringComparison.Ordinal);
        // The note stays off paper in every usage: print.css hides .no-print, not .note.
        Assert.Contains("class=\"note no-print\" id=\"@OfflineId\"", button, StringComparison.Ordinal);
        Assert.Contains("if (Api.IsUnreachable)\n            return;", button, StringComparison.Ordinal);
        Assert.Contains("if (SaveOff)\n            return;", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Button_ItsOwnId_TheFocusAfterUndo_AndTheAnswerGuards()
    {
        var button = Text("Components", "CookedButton.razor");

        // The button's own id, so the focus can go back to it when the sheet closes (docs/features/sheets.md).
        Assert.Contains("id=\"@($\"", button, StringComparison.Ordinal);
        // After Undo the focus goes to this button, else the last one, else the page's title (app.js).
        Assert.Contains("AfterUndo => $\"#{Key}-button, .cooked-button, main h1\"", button, StringComparison.Ordinal);
        // An answer from an earlier open must not fill this one: the generation counts the opens.
        Assert.Contains("generation != _openGeneration", button, StringComparison.Ordinal);
        // A save answer from before a newer open, or after a close, must not close a sheet or put its error above it.
        Assert.Contains("var stillCurrent = _open && generation == _openGeneration;", button, StringComparison.Ordinal);
    }

    [Fact]
    public void FoodRulesPage_TheRememberSwitch_SavesWithTheRules()
    {
        var page = Text("Pages", "FoodRulesPage.razor");

        Assert.Contains("@Cooked[\"RememberLabel\"]", page, StringComparison.Ordinal);
        Assert.Contains("@Cooked[\"RememberHelp\"]", page, StringComparison.Ordinal);
        Assert.Contains("_remember = rules.RememberWhatIAte;", page, StringComparison.Ordinal);
        Assert.Contains("_share, _remember, _spiceMax));", page, StringComparison.Ordinal);
    }
}
