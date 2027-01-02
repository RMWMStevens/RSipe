using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The markup of the At home feature (R1, R11, R12, R25): the card on the week plan, the button on the shopping
/// list, the gate of the page, the ready-to-eat heading and the at-home section. The client has no component
/// tests, so the markup is read as text.
/// </summary>
public sealed class AtHomeMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Client, relative.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void WeekPage_HasTheAtHomeCardAboveTheDays()
    {
        var page = Read("Pages/WeekPage.razor");

        var card = page.IndexOf("week-at-home-title", StringComparison.Ordinal);
        var days = page.IndexOf("class=\"day-cards\"", StringComparison.Ordinal);
        Assert.True(card > 0 && days > 0 && card < days, "The At home card stands above the day cards.");
        Assert.Contains("GoButton Href=\"week/at-home\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void ShoppingPage_CentresTheButtonAboveRecipesAndItems_AndKeepsTheAtHomeSection()
    {
        var page = Read("Pages/ShoppingPage.razor");
        const string Button = "GoButton Href=\"week/at-home\"";

        Assert.Equal(2, page.Split(Button, StringSplitOptions.None).Length - 1);
        var empty = page.IndexOf("<EmptyState", StringComparison.Ordinal);
        var emptyButton = page.IndexOf(Button, empty, StringComparison.Ordinal);
        var goToRecipes = page.IndexOf("@Text[\"GoToRecipes\"]", emptyButton, StringComparison.Ordinal);
        var itemsRow = page.IndexOf("class=\"shopping-at-home\"", goToRecipes, StringComparison.Ordinal);
        var itemsButton = page.IndexOf(Button, itemsRow, StringComparison.Ordinal);
        var columns = page.IndexOf("class=\"shopping-columns\"", itemsButton, StringComparison.Ordinal);
        Assert.True(empty > 0 && emptyButton > empty && goToRecipes > emptyButton && itemsRow > goToRecipes && itemsButton > itemsRow && columns > itemsButton);
        Assert.DoesNotContain(Button, page[..page.IndexOf("@if (!Account.IsSignedIn)", StringComparison.Ordinal)], StringComparison.Ordinal);
        var css = Read("wwwroot/css/account-shopping-and-groups.css");
        var rule = Regex.Match(css, @"\.shopping-at-home\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        Assert.Contains("display: flex;", rule, StringComparison.Ordinal);
        Assert.Contains("justify-content: center;", rule, StringComparison.Ordinal);
        // No lines before the At home list is read or failed.
        Assert.Contains("_rulesSettled && _atHomeSettled", page, StringComparison.Ordinal);
        Assert.Contains("_result.AtHome.Count > 0", page, StringComparison.Ordinal);
        Assert.Contains("shopping-at-home-title", page, StringComparison.Ordinal);
        // The sum takes the list off.
        Assert.Contains("RecipeText.Language, _atHome?.Items)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomePage_HasItsRouteTheReadyHeadingAndTheAddSheet()
    {
        var page = Read("Pages/AtHomePage.razor");

        Assert.Contains("@page \"/week/at-home\"", page, StringComparison.Ordinal);
        Assert.Contains("ReadyHeading", page, StringComparison.Ordinal);
        Assert.Contains("<AtHomeSheet", page, StringComparison.Ordinal);
        Assert.Contains("<OfflineGate OnBack=\"OnBackAsync\">", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomePage_FollowsTheAccountAndClosesTheSheetOnSignOut()
    {
        var page = Read("Pages/AtHomePage.razor");

        // A session that ends while the page is open re-renders it to the sign-in notice.
        Assert.Contains("Account.Changed += OnAccountChanged", page, StringComparison.Ordinal);
        Assert.Contains("Account.Changed -= OnAccountChanged", page, StringComparison.Ordinal);
        // The open sheet closes through the browser, not by leaving the markup without a close.
        Assert.Contains("BrowserDialog.Close(AtHomeSheet.SheetId)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomeSheet_OffersTheReadyOptionBelowTheFindings()
    {
        var sheet = Read("Components/AtHomeSheet.razor");

        var options = sheet.IndexOf("at-home-options", StringComparison.Ordinal);
        var ready = sheet.IndexOf("ReadyOption", StringComparison.Ordinal);
        Assert.True(options > 0 && ready > options, "The ready-to-eat option comes after the ingredient options.");
        Assert.Contains("IngredientMatch.Find", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomeSheet_GuardsTheSaveCountsEachPickAndClosesWithAButton()
    {
        var sheet = Read("Components/AtHomeSheet.razor");

        // A second tap while the save runs does nothing, and each saved pick leaves the picks.
        Assert.Contains("if (_busy || !CanSave)", sheet, StringComparison.Ordinal);
        Assert.Contains("_picked.Remove(row)", sheet, StringComparison.Ordinal);
        // Each pick has its count with − and +, sent with the add.
        Assert.Contains("OnStep=\"delta => Step(row, delta)\"", sheet, StringComparison.Ordinal);
        Assert.Contains("row.InFreezer, row.Count)", sheet, StringComparison.Ordinal);
        // A visible way to close, before Save, and no pull-to-refresh over the picks.
        var close = sheet.IndexOf("button-outline", StringComparison.Ordinal);
        var save = sheet.IndexOf("<SaveButton", StringComparison.Ordinal);
        Assert.True(close > 0 && save > close, "The Close button stands before Save.");
        Assert.Contains("sheet-form no-pull-refresh", sheet, StringComparison.Ordinal);
        // The Close button closes through the browser, so the focus returns to what opened the sheet.
        Assert.Contains("@onclick=\"Close\"", sheet, StringComparison.Ordinal);
        Assert.Contains("BrowserDialog.Close(SheetId)", sheet, StringComparison.Ordinal);
        // A pick and a removed pick are said in a status region.
        Assert.Contains("visually-hidden\" role=\"status\">@_said", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomePage_KeepsTheCountOnUndoAndMovesTheFocusAfterARemoval()
    {
        var page = Read("Pages/AtHomePage.razor");

        Assert.Contains("item.InFreezer, count)", page, StringComparison.Ordinal);
        Assert.Contains("false, count)", page, StringComparison.Ordinal);
        Assert.Contains("_title.FocusAsync()", page, StringComparison.Ordinal);
        // Each row keeps its cross and its −, so the focus can move to the next row's button.
        Assert.Contains("@ref=\"_counts[item.Id]\"", page, StringComparison.Ordinal);
        var controls = Read("Components/AtHomeCount.razor");
        Assert.Contains("@ref=\"_cross\"", controls, StringComparison.Ordinal);
        Assert.Contains("@ref=\"_fewer\"", controls, StringComparison.Ordinal);
        Assert.Contains("_focusCross = next.Id", page, StringComparison.Ordinal);
        Assert.Contains("_focusFewer = next.Id", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pages/AtHomePage.razor")]
    [InlineData("Pages/WeekPage.razor")]
    [InlineData("Pages/ShoppingPage.razor")]
    public void Page_ReadsTheListAgainAfterAnUndo(string relative)
    {
        var page = Read(relative);

        Assert.Contains("AtHome.Restored += ", page, StringComparison.Ordinal);
        Assert.Contains("AtHome.Restored -= ", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomePage_UndoOfTheLastPackPutsOneBack() =>
        Assert.Contains("TakeOff(item with { Count = 1 }", Read("Pages/AtHomePage.razor"), StringComparison.Ordinal);

    [Fact]
    public void AtHomeApi_KeepsAnAnswerOnlyWhenTheGenerationHasNotMoved()
    {
        var api = Read("Services/AtHomeApi.cs");

        Assert.Contains("generation == kept.Generation", api, StringComparison.Ordinal);
    }

    [Fact]
    public void WeekPage_ShowsTheCardAfterAFailedAtHomeReadAndReadsAgain()
    {
        var page = Read("Pages/WeekPage.razor");

        Assert.Contains("_atHome is not null || _atHomeFailed", page, StringComparison.Ordinal);
        Assert.Contains("await ReadAtHomeAsync()", page, StringComparison.Ordinal);
    }

    // R15: the recipes that use something at home stand above all recipes, and are away during a search.
    [Fact]
    public void AddSheet_ShowsWhatUsesTheListAboveAllRecipesOutsideASearch()
    {
        var sheet = Read("Components/WeekAddSheet.razor");

        var uses = sheet.IndexOf("Home[\"UsesWhatYouHave\"]", StringComparison.Ordinal);
        var all = sheet.IndexOf("Home[\"AllYourRecipes\"]", StringComparison.Ordinal);
        Assert.True(uses > 0 && all > uses, "Uses what you have comes above All your recipes.");
        Assert.Contains("string.IsNullOrWhiteSpace(_query) ? _uses : []", sheet, StringComparison.Ordinal);
        // Its own read: without an answer the recipes still show.
        Assert.Contains("LoadAsync(), LoadReadyAsync(), LoadUsesAsync()", sheet, StringComparison.Ordinal);
        Assert.Contains("_uses = result.Value!.Mine", sheet, StringComparison.Ordinal);
    }

    // R16: only a new meal gets the freezer ingredients of the list ticked.
    [Fact]
    public void MealForm_TicksTheFrozenIngredientsAtHomeOnANewMealOnly()
    {
        var form = Read("Components/WeekMealForm.razor");

        Assert.Contains("!firstRender || Meal is not null || Recipe is null", form, StringComparison.Ordinal);
        Assert.Contains("item.InFreezer", form, StringComparison.Ordinal);
        Assert.Contains("_ticked.UnionWith(_atHomeFrozen", form, StringComparison.Ordinal);
        Assert.Contains("Meal is null ? _atHomeFrozen : Lines()", form, StringComparison.Ordinal);
    }

    // R14: the button opens the meal form, the name opens the recipe and Back returns to At home.
    [Fact]
    public void RecipeList_PlansWithTheMealFormAndLinksBackToAtHome()
    {
        var list = Read("Components/AtHomeRecipeList.razor");

        Assert.Contains("<RecipeWeekAdd", list, StringComparison.Ordinal);
        Assert.Contains("?from=at-home", list, StringComparison.Ordinal);
        Assert.Contains("RecipeText.PageOf(From)", Read("Components/RecipeTopRow.razor"), StringComparison.Ordinal);
        foreach (var page in new[] { "Pages/RecipePage.State.cs", "Pages/CookingPage.razor", "Pages/ContributedVariationPage.razor" })
        {
            Assert.Contains("RecipeText.KnownFrom(FromAddress)", Read(page), StringComparison.Ordinal);
        }
    }
}
