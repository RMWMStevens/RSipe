using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the rating's markup (docs/features/ratings.md). The client has no component tests, so the markup is read
/// as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class RecipeRatingMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheLine_IsForAPublishedRecipe_DirectlyUnderTheTitle_AndAboveTheDescription()
    {
        var page = Text("Pages", "RecipePage.razor");

        var row = page.IndexOf("<div class=\"recipe-title-row\">", StringComparison.Ordinal);
        var title = page.IndexOf("<RecipeTitle", StringComparison.Ordinal);
        var rating = page.IndexOf("<RecipeRatingSection", StringComparison.Ordinal);
        var description = page.IndexOf("class=\"recipe-description\"", StringComparison.Ordinal);
        var notes = page.IndexOf("<RecipeNoteSection", StringComparison.Ordinal);
        Assert.True(row > 0 && title > row && rating > title && description > rating && notes > description);
        Assert.Contains("@if (!recipe.IsDraft && recipe.Id > 0)", page[row..rating], StringComparison.Ordinal);
    }

    [Fact]
    public void TitleRow_StacksRateOnNarrowScreens_AndPlacesItBesideTheTitleOnWideScreens()
    {
        var narrow = Text("wwwroot", "css", "search-and-recipe-page.css");
        var wide = Text("wwwroot", "css", "wide-layout.css");

        var narrowRule = Regex.Match(narrow, @"\.recipe-title-row\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        var wideRule = Regex.Match(wide, @"\.recipe-title-row\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        var titleRule = Regex.Match(wide, @"\.recipe-title-row h1\s*\{(?<rule>[^}]*)\}").Groups["rule"].Value;
        var ratingRule = Regex.Match(wide, @"\.recipe-title-row \.rating-pill[^{]*\{(?<rule>[^}]*)\}").Groups["rule"].Value;

        Assert.Contains("display: flex;", narrowRule, StringComparison.Ordinal);
        Assert.Contains("flex-direction: column;", narrowRule, StringComparison.Ordinal);
        Assert.Contains("flex-direction: row;", wideRule, StringComparison.Ordinal);
        Assert.Contains("flex: 1;", titleRule, StringComparison.Ordinal);
        Assert.Contains("min-width: 0;", titleRule, StringComparison.Ordinal);
        Assert.Contains("flex: none;", ratingRule, StringComparison.Ordinal);
        Assert.Contains("margin-left: auto;", ratingRule, StringComparison.Ordinal);
    }

    // Separate keys keep a later move of either section into the same parent safe: Blazor requires unique keys among
    // siblings.
    [Fact]
    public void TheLineAndTheNotes_HaveKeysOfTheirOwn()
    {
        var page = Text("Pages", "RecipePage.razor");

        var rating = Regex.Match(page, "<RecipeRatingSection @key=\"(?<key>.*?)\" RecipeId=").Groups["key"].Value;
        var notes = Regex.Match(page, "<RecipeNoteSection @key=\"(?<key>.*?)\" @ref=").Groups["key"].Value;
        Assert.NotEqual("", rating);
        Assert.NotEqual("", notes);
        Assert.NotEqual(rating, notes);
    }

    // The Clear button goes away with its pick: the focus moves to the row's first star, not out of the sheet.
    [Fact]
    public void Clear_MovesTheFocusToTheRowsFirstStar_AndKeepsA44PxTarget()
    {
        var section = Text("Components", "RecipeRatingSection.razor");
        Assert.Contains("@ref=\"_stars[(row.Key, star)]\"", section, StringComparison.Ordinal);
        Assert.Contains("await _stars[(cleared, RecipeRatingRules.Min)].FocusAsync();", section, StringComparison.Ordinal);

        var css = Text("wwwroot", "css", "search-and-recipe-page.css");
        var rule = css[css.IndexOf(".star-clear {", StringComparison.Ordinal)..];
        Assert.Contains("min-width: 2.75rem;", rule[..rule.IndexOf('}')], StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_SaysSoWithUndo_WhichSavesTheRemovedStarsAgain()
    {
        var section = Text("Components", "RecipeRatingSection.razor");

        Assert.Contains("new RecipeRatingSave(own.WouldMakeAgain, own.Taste, own.TimeRight, own.Ease, ContributedVariationId, AuthorVariationName)", section, StringComparison.Ordinal);
        Assert.Contains("Button = Text[\"Undo\"], Pressed = () => _ = UndoAsync(removed), FocusNext = AfterUndo", section, StringComparison.Ordinal);
        Assert.Contains("await Recipes.SaveRatingAsync(RecipeId, removed);", section, StringComparison.Ordinal);
        Assert.Contains("Button = Text[\"TryAgain\"], Pressed = () => _ = UndoAsync(removed), FocusNext = AfterUndo", section, StringComparison.Ordinal);
        // The rating line takes the focus back, not the page's title.
        Assert.Contains("private const string AfterUndo = \".rating-pill, main h1\";", section, StringComparison.Ordinal);
    }

    // The sheet has no variation picker: a variation the recipe lost blocks the save until the recipe is opened again,
    // and would block the Undo for good.
    [Fact]
    public void ALostVariation_SaysToOpenTheRecipeAgain_AndUndoSavesTheStarsWithoutIt()
    {
        var section = Text("Components", "RecipeRatingSection.razor");

        Assert.Contains("_error = IsVariation(error)", section, StringComparison.Ordinal);
        Assert.Contains("? Words[\"RecipeChanged\"]", section, StringComparison.Ordinal);
        Assert.Contains("Errors: [var error, ..] } && IsVariation(error))", section, StringComparison.Ordinal);
        Assert.Contains("removed with { ContributedVariationId = null, AuthorVariationName = null }", section, StringComparison.Ordinal);
        Assert.Contains("error.Field is RecipeRatingRules.ContributedVariationField or RecipeRatingRules.AuthorVariationField;", section, StringComparison.Ordinal);
    }

    // The page knows that the original is on screen by _source and _recipe being one object (RecipeText.LangOf,
    // RecipeEditor.StartCopy). A new _source for newer ratings would break that, as it would for the notes.
    [Fact]
    public void NewerRatings_DoNotReplaceTheRecipe()
    {
        var pages = Directory.GetFiles(Path.Combine(Client, "Pages"))
            .Where(file => Path.GetFileName(file).StartsWith("RecipePage", StringComparison.Ordinal) || Path.GetFileName(file).StartsWith("CookingPage", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToList();

        Assert.All(pages, page => Assert.DoesNotMatch(@"_source\s*=\s*\w+ with\b", page));
        Assert.Contains(pages, page => page.Contains("_ratings = answer.Ratings;", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSheet_HasFourRows_WouldMakeAgainFirst_AndSaysWhoSeesTheStars()
    {
        var section = Text("Components", "RecipeRatingSection.razor");
        var rows = section[section.IndexOf("private List<StarRow> Rows", StringComparison.Ordinal)..];

        var again = rows.IndexOf("RecipeRatingRules.WouldMakeAgainField", StringComparison.Ordinal);
        var taste = rows.IndexOf("RecipeRatingRules.TasteField", StringComparison.Ordinal);
        var timeRight = rows.IndexOf("RecipeRatingRules.TimeRightField", StringComparison.Ordinal);
        var ease = rows.IndexOf("RecipeRatingRules.EaseField", StringComparison.Ordinal);
        Assert.True(again > 0 && taste > again && timeRight > taste && ease > timeRight);
        Assert.Contains("Words[\"GroupsSee\"]", section, StringComparison.Ordinal);
        Assert.Contains("Words[\"RemoveMine\"]", section, StringComparison.Ordinal);
        // Would make again is needed: the error sits at its row.
        Assert.Contains("row.Key == RecipeRatingRules.WouldMakeAgainField && _rowError is not null", section, StringComparison.Ordinal);
        Assert.Contains("_picked.GetValueOrDefault(RecipeRatingRules.WouldMakeAgainField) is not { }", section, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStars_AreRadioGroups_WithAWordAtBothEnds()
    {
        var section = Text("Components", "RecipeRatingSection.razor");

        Assert.Contains("role=\"radiogroup\"", section, StringComparison.Ordinal);
        Assert.Contains("type=\"radio\"", section, StringComparison.Ordinal);
        Assert.Contains("class=\"star-ends\" aria-hidden=\"true\"", section, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@StarLabel(row, star)\"", section, StringComparison.Ordinal);
        // The picked stars fill up to the pick, as a shape and not by colour alone.
        Assert.Contains(".stars:has(input:checked)", Text("wwwroot", "css", "search-and-recipe-page.css"), StringComparison.Ordinal);
    }

    [Fact]
    public void AnOptionalRow_WithAPick_HasAClearButton_AsALinkButton()
    {
        var section = Text("Components", "RecipeRatingSection.razor");

        // Only an optional row that has a pick shows the button; the needed row never does.
        Assert.Contains("row.Key != RecipeRatingRules.WouldMakeAgainField && row.Mine is not null", section, StringComparison.Ordinal);
        // The app's pattern for a small action beside text, as "Clear all" uses it: no underlined text control.
        Assert.Contains("class=\"link-button star-clear\"", section, StringComparison.Ordinal);
        var css = Text("wwwroot", "css", "search-and-recipe-page.css");
        var rule = css[css.IndexOf(".star-clear {", StringComparison.Ordinal)..];
        Assert.DoesNotContain("underline", rule[..rule.IndexOf('}')], StringComparison.Ordinal);
        // The row's name stays in the accessible name, visually hidden.
        Assert.Contains("<span class=\"visually-hidden\">@($\" {row.Name}\")</span>", section, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRowError_IsLinkedToTheStarsOfItsRow_AndMarksThemInvalid()
    {
        var section = Text("Components", "RecipeRatingSection.razor");

        Assert.Contains("aria-describedby=\"@(row.Key == RecipeRatingRules.WouldMakeAgainField && _rowError is not null ? \"rating-row-error\" : null)\"", section, StringComparison.Ordinal);
        Assert.Contains("aria-invalid=\"@(row.Key == RecipeRatingRules.WouldMakeAgainField && _rowError is not null ? \"true\" : null)\"", section, StringComparison.Ordinal);
        Assert.Contains("<FieldError Id=\"rating-row-error\"", section, StringComparison.Ordinal);
    }

    // The numbers follow the app's culture (4,3 in Dutch, 4.3 in English); a fixed culture would show the wrong
    // decimal mark. These assertions failed before the culture fix.
    [Fact]
    public void TheNumbers_UseTheCurrentCulture()
    {
        Assert.Contains("Average.ToString(\"0.0\", CultureInfo.CurrentCulture)", Text("Components", "RatingNumber.razor"), StringComparison.Ordinal);

        var section = Text("Components", "RecipeRatingSection.razor");
        Assert.Contains("WouldMakeAgainAverage.ToString(\"0.0\", CultureInfo.CurrentCulture)", section, StringComparison.Ordinal);
        Assert.Contains("rowAverage.ToString(\"0.0\", CultureInfo.CurrentCulture)", section, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCards_ShowTheNumberBeforeTheTime_AndThePinnedCardsToo()
    {
        var cards = Text("Components", "RecipeCardList.razor");

        var rating = cards.IndexOf("<RatingNumber Average=\"average\" />", StringComparison.Ordinal);
        var clock = cards.IndexOf("@ClockIcon", StringComparison.Ordinal);
        Assert.True(rating > 0 && clock > rating);
        Assert.Contains("recipe.RatingAverage is not null || meta.Length > 0", cards, StringComparison.Ordinal);

        var pinned = Text("Pages", "RecipeList.razor");
        Assert.Contains("recipe.RatingAverage is { } average", pinned, StringComparison.Ordinal);
        Assert.Contains("<RatingNumber Average=\"average\" />", pinned, StringComparison.Ordinal);
    }

    [Fact]
    public void BestRated_IsANewSort_OnBothPages()
    {
        var menu = Text("Components", "RecipeSortMenu.razor");

        Assert.Contains("RecipeSortBy.BestRated", menu, StringComparison.Ordinal);
        Assert.Contains("Text[\"SortBestRated\"]", menu, StringComparison.Ordinal);
        // The one menu serves the start screen and the Find page.
        Assert.Contains("<RecipeSortMenu", Text("Pages", "RecipeList.razor"), StringComparison.Ordinal);
        Assert.Contains("<RecipeSortMenu", Text("Pages", "FindPage.razor"), StringComparison.Ordinal);
    }
}
