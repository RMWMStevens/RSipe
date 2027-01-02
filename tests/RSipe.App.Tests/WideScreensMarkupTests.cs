using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>The wide Home, Find, Offers and recipe markup (docs/features/wide-layout.md).</summary>
public sealed class WideScreensMarkupTests
{
    private static string Source(params string[] path) =>
        File.ReadAllText(Path.Combine([Repository.Root(), "src", "RSipe.Client", .. path]));

    [Fact]
    public void Home_WideTitleAndSidebar_HaveTheDirectActions()
    {
        var home = Source("Pages", "RecipeList.razor");

        Assert.Contains("@if (Wide.IsWide)", home, StringComparison.Ordinal);
        Assert.Contains("@if (Offers.Available == true)", home, StringComparison.Ordinal);
        Assert.Contains("class=\"button button-primary\" href=\"find\"", home, StringComparison.Ordinal);
        Assert.Contains("OwnerButtons=\"@(RecipeOwnerFilter.Offers(Store.Recipes ?? [], HomeSearch.Status) ? OwnerButtons : null)\" ShowEating=\"Started\"", home, StringComparison.Ordinal);
        Assert.Contains("@if (ShowFind && !Wide.IsWide)", home, StringComparison.Ordinal);
        Assert.Contains("class=\"button button-outline owner-choice-button", home, StringComparison.Ordinal);
        Assert.Contains("@(picked == RecipeOwner.All ? Text[\"OwnerAllShort\"] : picked == RecipeOwner.Others ? Text[\"OwnerOthersShort\"] : OwnerName(picked))", home, StringComparison.Ordinal);
        Assert.Contains("aria-pressed=\"@(Picked == picked ? \"true\" : \"false\")\"", home, StringComparison.Ordinal);
    }

    [Fact]
    public void WideSidebar_WithTheApprovedMockup_UsesShortLabelsAndANeutralEatingButton()
    {
        var home = Source("Pages", "RecipeList.razor");
        var find = Source("Pages", "FindPage.razor");
        var sidebar = Source("Components", "RecipeSearchSidebar.razor");
        var sort = Source("Components", "RecipeSortMenu.razor");
        var eating = Source("Components", "EatingButton.razor");

        Assert.Contains("@OffersTexts[\"OffersWideButton\"]", home, StringComparison.Ordinal);
        Assert.Contains("Text[\"OwnerAllShort\"]", home, StringComparison.Ordinal);
        Assert.Contains("Placeholder=\"@Placeholder\"", sidebar, StringComparison.Ordinal);
        Assert.Contains("Placeholder=\"@Text[\"SearchYourRecipes\"]\"", home, StringComparison.Ordinal);
        Assert.Contains("Placeholder=\"@Text[\"SearchButton\"]\"", find, StringComparison.Ordinal);
        Assert.Contains("<span>@Text[\"SortShort\"]</span>", sort, StringComparison.Ordinal);
        Assert.Contains("@(Count > 1 && !Wide ? \"toolbar-on\" : \"\")", eating, StringComparison.Ordinal);
    }

    [Fact]
    public void FindAndOffers_KeepOnlyTheirOwnSidebarControls()
    {
        var find = Source("Pages", "FindPage.razor");
        var offers = Source("Pages", "OffersPage.razor");

        Assert.Contains("<RecipeSearchSidebar", find, StringComparison.Ordinal);
        Assert.DoesNotContain("OwnerButtons=", find, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowEating=", find, StringComparison.Ordinal);
        Assert.Contains("class=\"recipe-sidebar offer-sidebar\"", offers, StringComparison.Ordinal);
        Assert.Contains("@Text[\"YourStores\"]", offers, StringComparison.Ordinal);
        Assert.Contains("@Text[\"ChangeButton\"]", offers, StringComparison.Ordinal);
        Assert.Contains("<span class=\"wide-word\">@StatisticsTexts[\"Statistics\"]</span>", offers, StringComparison.Ordinal);
    }

    [Fact]
    public void WideFilters_StayInOnePlace_AndTheirBadgeCountsOnlyTheSheet()
    {
        var sidebar = Source("Components", "RecipeSearchSidebar.razor");
        var panel = Source("Components", "RecipeFilterPanel.razor");
        var menu = Source("Components", "RecipeFiltersMenu.razor");
        var bar = Source("Components", "RecipeSearchBar.razor");

        Assert.Contains("<RecipeQuickFilters", sidebar, StringComparison.Ordinal);
        Assert.Contains("<RecipeFiltersMenu", sidebar, StringComparison.Ordinal);
        Assert.Contains("Wide=\"true\"", sidebar, StringComparison.Ordinal);
        Assert.Contains("@if (!Wide)", panel, StringComparison.Ordinal);
        Assert.Contains("ShowButton=\"@(!Wide)\"", panel, StringComparison.Ordinal);
        Assert.Contains("Open=\"@(Wide || _moreOpen)\"", panel, StringComparison.Ordinal);
        Assert.Contains("Wide ? Query.MoreFilterCount : Query.FilterCount", menu, StringComparison.Ordinal);
        Assert.Contains("$\"{label}: {Text[\"MoreFiltersOn\", filters]}\"", menu, StringComparison.Ordinal);
        Assert.Contains("<ul class=\"filter-chips\"", bar, StringComparison.Ordinal);
        Assert.Contains("@if (!Wide)\n    {\n        @ChildContent\n    }", bar, StringComparison.Ordinal);
        Assert.DoesNotContain("SliderSteps()", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("PickReadyAsync", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchField_ShareStateAndReopensOnAPhone_WithText()
    {
        var field = Source("Components", "RecipeSearchField.razor");
        var sidebar = Source("Components", "RecipeSearchSidebar.razor");

        Assert.Contains("value=\"@State.Text\" @oninput=\"OnInput\"", field, StringComparison.Ordinal);
        Assert.Contains("if (AlwaysOpen && State.Text.Length > 0)", field, StringComparison.Ordinal);
        Assert.Contains("State.SearchOpen = true;", field, StringComparison.Ordinal);
        Assert.Contains("AlwaysOpen=\"true\"", sidebar, StringComparison.Ordinal);
        Assert.Contains("id=\"recipe-search\"", field, StringComparison.Ordinal);
        Assert.DoesNotContain("IdPrefix", field, StringComparison.Ordinal);
        Assert.DoesNotContain("OnCloseSearch", sidebar, StringComparison.Ordinal);
    }

    [Fact]
    public void UnusedWideHooks_StayRemoved()
    {
        var bar = Source("Components", "RecipeSearchBar.razor");
        var sidebar = Source("Components", "RecipeSearchSidebar.razor");
        var panel = Source("Components", "RecipeFilterPanel.razor");
        var cook = Source("Components", "RecipeCookActions.razor");
        var offers = Source("Pages", "OffersPage.razor");
        var note = Source("Components", "RecipeNoteSection.razor");

        Assert.Contains("@if (!Wide && State.SearchOpen)", bar, StringComparison.Ordinal);
        Assert.DoesNotContain("sidebar-control", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("filter-panel-wide", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("wide-start", cook, StringComparison.Ordinal);
        Assert.DoesNotContain("offer-layout", offers, StringComparison.Ordinal);
        Assert.DoesNotContain("note-edit-button", note, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeRows_SplitWideDetailsRatingAndTime_AndKeepTheNarrowMeta()
    {
        var cards = Source("Components", "RecipeCardList.razor");
        var text = Source("Components", "RecipeText.cs");

        Assert.Contains("@if (Wide.IsWide)", cards, StringComparison.Ordinal);
        Assert.Contains("recipe-card-details", cards, StringComparison.Ordinal);
        Assert.Contains("recipe-card-rating", cards, StringComparison.Ordinal);
        Assert.Contains("recipe-card-time", cards, StringComparison.Ordinal);
        Assert.Contains("var meta = RecipeText.CardMeta(Text, recipe);", cards, StringComparison.Ordinal);
        Assert.Contains("public static string CardDetails", text, StringComparison.Ordinal);
        Assert.Contains("return details.Length == 0 ? Minutes(text, minutes) : $\"{Minutes(text, minutes)} · {details}\";", text, StringComparison.Ordinal);
    }

    [Fact]
    public void PinnedRows_ShareTheLoadedWideContentGeometry()
    {
        var home = Source("Pages", "RecipeList.razor");
        var pinned = home[home.IndexOf("private RenderFragment PinnedRow", StringComparison.Ordinal)..];
        var cards = Source("Components", "RecipeCardList.razor");
        var marks = Source("Components", "RecipeCardMarks.razor");
        var css = Source("wwwroot", "css", "wide-layout.css");

        Assert.Contains("<span class=\"pin-card-wide-marks\"><RecipeCardMarks Recipe=\"recipe\" /></span>", pinned, StringComparison.Ordinal);
        Assert.Contains("<RecipeCardMarks Recipe=\"recipe\" Offer=\"SumOf(recipe.Id)\" />", cards, StringComparison.Ordinal);
        Assert.Contains("if (Recipe.WarnsOfRules)", marks, StringComparison.Ordinal);
        Assert.Contains("if (Recipe.FitMark != RecipeFilterFit.None)", marks, StringComparison.Ordinal);
        Assert.Contains("var details = RecipeText.CardDetails(Text, recipe);", pinned, StringComparison.Ordinal);
        Assert.Contains("class=\"recipe-card-title\"", pinned, StringComparison.Ordinal);
        Assert.Contains("class=\"recipe-card-subline\"", pinned, StringComparison.Ordinal);
        Assert.Contains("recipe-card-meta recipe-card-rating", pinned, StringComparison.Ordinal);
        Assert.Contains("recipe-card-meta recipe-card-time", pinned, StringComparison.Ordinal);
        Assert.Contains(".recipes .pin-card > .recipe-card-title > .pin-card-name", css, StringComparison.Ordinal);
        Assert.Contains("-webkit-line-clamp: unset;", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .pin-card-wide-details", css, StringComparison.Ordinal);
        Assert.Contains(".pin-card-wide-details,\n.pin-card-wide-marks {\n    display: none;", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .pin-card-wide-marks {\n        display: contents;", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .pin-card-narrow-author", css, StringComparison.Ordinal);
    }

    [Fact]
    public void PinnedRows_ShareTheLoadedInkBottomBorders()
    {
        var css = Source("wwwroot", "css", "wide-layout.css");

        Assert.Contains("html[data-look=\"ink\"] .recipes .pinned-row > li {\n        border-bottom: 1px solid var(--border);\n    }", css, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadingRows_ShareTheLoadedWideListAndBoxGeometry()
    {
        var loading = Source("Components", "Loading.razor");
        var css = Source("wwwroot", "css", "wide-layout.css");

        Assert.Contains("<ul class=\"recipe-list loading-card-list\">", loading, StringComparison.Ordinal);
        Assert.Contains("<li>@Card()</li>", loading, StringComparison.Ordinal);
        Assert.Contains("html .recipes .loading-card-list > li", css, StringComparison.Ordinal);

        var start = css.IndexOf("    .recipes .loading-card,", StringComparison.Ordinal);
        var rule = css[start..css.IndexOf("}", start, StringComparison.Ordinal)];
        foreach (var declaration in new[]
        {
            "grid-template-columns: 64px minmax(0, 1fr);",
            "gap: 0.125rem 1rem;",
            "box-sizing: border-box;",
            "min-height: 84px;",
            "height: auto;",
            "padding: 0.625rem 1rem 0.625rem 0.625rem;",
            "border: 0;"
        })
        {
            Assert.Contains(declaration, rule, StringComparison.Ordinal);
        }

        Assert.Contains("grid-template-columns: 64px minmax(0, 1fr) 4rem 6rem;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("grid-template-columns: 64px minmax(0, 1fr) 4rem 5.5rem;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("gap: 0.125rem 0.75rem;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("padding-inline: 0.625rem 0.75rem;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeActions_ShareTheFactoryAndRenderOneCookPair()
    {
        var add = Source("Components", "RecipeAddMenu.razor");
        var more = Source("Components", "RecipeMoreMenu.razor");
        var column = Source("Components", "RecipeActionColumn.razor");
        var page = Source("Pages", "RecipePage.razor");
        var top = Source("Components", "RecipeTopRow.razor");

        Assert.Contains("RecipeActionRowFactory.Add", add, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add", column, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.More", more, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.More", column, StringComparison.Ordinal);
        Assert.Contains("<RecipeActionColumn", page, StringComparison.Ordinal);
        Assert.Contains("@if (!Wide.IsWide)", page, StringComparison.Ordinal);
        Assert.Contains("@if (!Wide.IsWide)", top, StringComparison.Ordinal);
        Assert.Contains("IdPrefix=\"wide-action-\"", column, StringComparison.Ordinal);
        Assert.Contains("IdPrefix=\"add-row-\"", add, StringComparison.Ordinal);
        Assert.Contains("IdPrefix=\"more-row-\"", more, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeActionVisibility_SharesTheFactoryRules()
    {
        var factory = Source("Components", "RecipeActionRowFactory.cs");
        var column = Source("Components", "RecipeActionColumn.razor");
        var top = Source("Components", "RecipeTopRow.razor");
        var add = Source("Components", "RecipeAddMenu.razor");
        var more = Source("Components", "RecipeMoreMenu.razor");

        Assert.Contains("(!recipe.IsDraft && !gone) || recipe.Id < 0", factory, StringComparison.Ordinal);
        Assert.Contains("recipe.IsMine || admin", factory, StringComparison.Ordinal);
        Assert.Contains("var showPin = recipe.Id > 0 && !gone;", factory, StringComparison.Ordinal);
        Assert.Contains("history.Offers(recipe, kept, admin)", factory, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.ShowsAdd(Recipe, Gone)", top, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.ShowsEdit(Recipe, Admin)", top, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add(Text, WeekWords, NoteWords, Recipe, Gone", column, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add(Text, Words, Notes, Recipe, Gone", add, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.More(Text, Recipe, Gone, Admin, History, Device.Find(Recipe.Id)", column, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.More(Text, Recipe, Gone, Admin, History, Device.Find(Recipe.Id)", more, StringComparison.Ordinal);
        Assert.DoesNotContain("HistoryAddress", column + top, StringComparison.Ordinal);
    }

    [Fact]
    public void WideCss_PreservesActionOrderAndListSpacing()
    {
        var css = Source("wwwroot", "css", "wide-layout.css");

        Assert.Contains(".recipe-sidebar .chips .chip-type {\n        padding-inline: 0.75rem;", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipe-sidebar .type-picker-wide .chip-type", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-head-columns:not(:has(.recipe-photo)) .recipe-action-start .cook-actions,", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipe-actions > .cook-actions", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".cook-actions > .cook-start", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipes .recipe-list .recipe-card", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-main > .search:has(> .search-status.visually-hidden:only-child)", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-main > .search:has(> .list-bar)", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".pinned-wide:has(+ .recipe-list)", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".pinned-wide + .recipe-list", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-action-start .cooked-button", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .recipe-list:not(.import-jobs) > li:not(.import-job)", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .recipe-list:not(.import-jobs) > li + li", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .recipe-card:has(> .recipe-card-photo) > .recipe-card-title", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipes .recipe-list {\n", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipes .recipe-card >", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".recipes .recipe-card,\n", css, StringComparison.Ordinal);
        Assert.Contains("grid-area: rating;\n        align-self: center;", css, StringComparison.Ordinal);
        Assert.Contains("grid-area: time;\n        align-self: center;", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-main:only-child", css, StringComparison.Ordinal);
        Assert.Contains("grid-column: 1 / -1;", css, StringComparison.Ordinal);
        Assert.Contains("html[data-look=\"ink\"] .recipes .loading-card", css, StringComparison.Ordinal);
        Assert.Contains("html[data-look=\"ink\"] .recipes .loading-thumb", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .loading-thumb,\n    html[data-look=\"ink\"] .recipes .loading-thumb {\n        grid-column: 1;", css, StringComparison.Ordinal);
        Assert.Contains(".list-bar {\n        display: none;", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .pinned-row > li", css, StringComparison.Ordinal);
        Assert.Contains(".recipes .pin-card:has(> .pin-card-photo)", css, StringComparison.Ordinal);
        Assert.Contains(".pinned-row {\n        height: auto;", css, StringComparison.Ordinal);
        Assert.Contains(".pinned-row > li {\n        flex: none;\n        width: 100%;\n    }", css, StringComparison.Ordinal);
        Assert.Contains("min-height: 84px;\n        height: auto;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("\n        height: 84px;", css, StringComparison.Ordinal);
        Assert.Contains(".recipes > .page-top:has(.home-mark) {\n        min-height: 44px;", css, StringComparison.Ordinal);
        Assert.Contains(".recipe-card-subline .offer-line", css, StringComparison.Ordinal);
        Assert.Contains("flex-basis: 100%;", css, StringComparison.Ordinal);
        Assert.Contains(".round-button:has(> .wide-word)", css, StringComparison.Ordinal);
        Assert.Contains("padding-inline: 0.75rem;\n        font-size: var(--text-s);\n        font-weight: 600;", css, StringComparison.Ordinal);
        Assert.Contains("max-height: calc(100dvh - 8rem - var(--error-bar, 0px));", css, StringComparison.Ordinal);
        Assert.Contains("):not(:has(.recipe-actions-loading)) .recipe-actions", css, StringComparison.Ordinal);
    }

    [Fact]
    public void WrittenOutControls_KeepTheirLabelsBadgesAndNarrowWords()
    {
        var week = Source("Layout", "WeekButton.razor");
        var shopping = Source("Layout", "ShoppingButton.razor");
        var account = Source("Layout", "AccountButton.razor");
        var editor = Source("Pages", "Editor", "EditBasics.razor");
        var note = Source("Components", "RecipeNoteSection.razor");

        Assert.Contains("<span class=\"wide-word\">@Text[\"WeekTitle\"]</span>", week, StringComparison.Ordinal);
        Assert.Contains("<span class=\"wide-word\">@Text[\"ShoppingTitle\"]</span>", shopping, StringComparison.Ordinal);
        Assert.Contains("class=\"icon-badge\" aria-hidden=\"true\"", shopping, StringComparison.Ordinal);
        Assert.Contains("<span class=\"wide-word\">@Text[\"Account\"]</span>", account, StringComparison.Ordinal);
        Assert.Contains("class=\"icon-badge\" aria-hidden=\"true\"", account, StringComparison.Ordinal);
        Assert.Contains("<span class=\"wide-word\">@Text[\"DeleteRecipe\"]</span>", editor, StringComparison.Ordinal);
        Assert.Contains("<span class=\"wide-word\">@Text[\"EditButton\"]</span>", note, StringComparison.Ordinal);
        Assert.Contains("Wide.IsWide ? Text[\"EditButton\"].Value : Words[\"Edit\"].Value", note, StringComparison.Ordinal);
        Assert.Contains("$\"{Text[\"EditButton\"]}: {Words[\"Yours\"]}\"", note, StringComparison.Ordinal);
    }

    [Fact]
    public void TypePicker_WideShowsEveryTypeWithoutTheMeasuringRow()
    {
        var picker = Source("Components", "TypePicker.razor");

        var wide = picker.IndexOf("@if (Wide.IsWide)", StringComparison.Ordinal);
        var all = picker.IndexOf("RecipeTypeOrder.All", wide, StringComparison.Ordinal);
        var narrow = picker.IndexOf("id=\"types-measure\"", wide, StringComparison.Ordinal);
        Assert.True(wide > 0 && all > wide && narrow > all);
        Assert.Contains("StopObserving();", picker, StringComparison.Ordinal);
        Assert.Contains("Wide.Start();", picker, StringComparison.Ordinal);
    }

    [Fact]
    public void Loading_HoldsTheWideSidebarRowsAndActionColumn_FromTheFirstRender()
    {
        var home = Source("Pages", "RecipeList.razor");
        var find = Source("Pages", "FindPage.razor");
        var offers = Source("Pages", "OffersPage.razor");
        var recipe = Source("Components", "RecipeLoading.razor");
        var loading = Source("Components", "Loading.razor");

        Assert.Contains("recipe-sidebar-placeholder", home, StringComparison.Ordinal);
        Assert.Contains("recipe-sidebar-placeholder", find, StringComparison.Ordinal);
        var waiting = offers.IndexOf("@if (_outcome is null)", StringComparison.Ordinal);
        var loaded = offers.IndexOf("else if (_outcome == ApiOutcome.NotFound)", waiting, StringComparison.Ordinal);
        var shapes = offers[waiting..loaded];
        Assert.Contains("recipe-layout", shapes, StringComparison.Ordinal);
        Assert.Contains("recipe-sidebar-placeholder", shapes, StringComparison.Ordinal);
        Assert.DoesNotContain("Wide.IsWide", shapes, StringComparison.Ordinal);
        Assert.Contains("recipe-action-column recipe-action-loading", recipe, StringComparison.Ordinal);
        Assert.Contains("loading-variation", loading, StringComparison.Ordinal);
    }

    [Fact]
    public void Forms_ReturnFocusToTheirOwnWideAction_EvenAfterNoteDelete()
    {
        var actions = Source("Pages", "RecipePage.Actions.cs");
        var state = Source("Pages", "RecipePage.State.cs");
        var page = Source("Pages", "RecipePage.razor");
        var notes = Source("Components", "RecipeNoteSection.razor");

        Assert.Contains("OnClosed=\"CloseWeekAsync\"", page, StringComparison.Ordinal);
        Assert.Contains("OnClosed=\"CloseNoteAsync\"", page, StringComparison.Ordinal);
        Assert.Contains("private Task CloseWeekAsync() => FocusAfterCloseAsync(\"#wide-action-week\");", actions, StringComparison.Ordinal);
        Assert.Contains("private Task CloseNoteAsync() => FocusAfterCloseAsync(\"#wide-action-note\");", actions, StringComparison.Ordinal);
        Assert.Contains("await JS.InvokeVoidAsync(\"rsipe.focus\", wideSelector);", actions, StringComparison.Ordinal);
        Assert.DoesNotContain("_returnFocus", actions + state, StringComparison.Ordinal);
        var take = notes[notes.IndexOf("private async Task TakeAsync", StringComparison.Ordinal)..];
        Assert.Contains("if (notes.Any(note => note.By is null))", take, StringComparison.Ordinal);
        Assert.Contains("await OnClosed.InvokeAsync();", take, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pages/RecipeSearchPage.cs")]
    [InlineData("Pages/RecipePage.State.cs")]
    [InlineData("Pages/OffersPage.razor")]
    [InlineData("Components/TypePicker.razor")]
    public void WideStart_AfterTheFirstRender_YieldsFirst(string file)
    {
        var source = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", file.Replace('/', Path.DirectorySeparatorChar)));

        var first = source.IndexOf("firstRender", StringComparison.Ordinal);
        var yield = source.IndexOf("await Task.Yield();", first, StringComparison.Ordinal);
        var start = source.IndexOf("Wide.Start();", first, StringComparison.Ordinal);
        Assert.True(first > 0 && yield > first && start > yield);
    }
}
