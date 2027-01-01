using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

// What a screen reader hears for a change that only shows on screen. The markup is read as text: each page must keep its
// region and give it a text. That no region starts inside an @if is UiTextTests.StatusRegion_NeverStartsInsideAnIf.
public sealed class ScreenReaderTests
{
    [Theory]
    [InlineData("Components/RecipeServings.razor", "Text[\"ScaledServings\"")]
    [InlineData("Components/IngredientFilterPicker.razor", "role=\"status\">@(NoMatch")]
    [InlineData("Components/IngredientFilterPicker.razor", "Text[\"SaidPicked\"")]
    [InlineData("Components/IngredientFilterPicker.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Components/IngredientPick.razor", "role=\"status\">@(NoMatch")]
    [InlineData("Components/IngredientPick.razor", "Text[\"SaidPicked\"")]
    [InlineData("Components/IngredientAdminFields.razor", "Words[\"NevoFound\", count]")]
    [InlineData("Components/ImportJobCards.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Components/RecipeNoteSection.razor", "Words[\"SaidSaved\"]")]
    [InlineData("Components/RecipeNoteSection.razor", "Words[\"SaidDeleted\"]")]
    [InlineData("Components/VariationPicker.razor", "OnRemoved.InvokeAsync((variation.Variation.Name, ContributedLang(variation)))")]
    [InlineData("Pages/RecipePage.Variations.cs", "Text[\"SaidRemoved\"")]
    [InlineData("Pages/RecipePage.Actions.cs", "Text[pin ? \"SaidPinned\" : \"SaidUnpinned\"")]
    [InlineData("Pages/Editor/EditIngredients.razor", "Text[\"LineMovedSection\"")]
    [InlineData("Pages/Editor/EditIngredients.razor", "Text[\"LineMoved\", name")]
    [InlineData("Pages/Editor/EditSteps.razor", "Text[\"StepMoved\"")]
    [InlineData("Pages/Editor/EditSteps.razor", "Text[\"StepMovedList\"")]
    [InlineData("Pages/WeekPage.razor", "Text[\"SaidSaved\"")]
    [InlineData("Pages/WeekPage.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Pages/ShoppingPage.razor", "Text[\"SaidListCleared\"]")]
    [InlineData("Pages/ShoppingPage.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Pages/SwapsPage.razor", "Food[\"SwapsSaidAdded\"")]
    [InlineData("Pages/SwapsPage.razor", "Food[\"SwapsSaidSaved\"")]
    [InlineData("Pages/SwapsPage.razor", "Food[\"SwapsSaidRemoved\"")]
    [InlineData("Pages/SwapsPage.razor", "Food[\"SwapsSaidMoved\"")]
    [InlineData("Pages/People.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Pages/People.razor", "Text[\"GroupInviteBackStatus\"")]
    [InlineData("Pages/IngredientsPage.razor", "Text[\"SaidAdded\"")]
    [InlineData("Pages/IngredientsPage.razor", "Text[\"SaidSaved\"")]
    [InlineData("Pages/IngredientsPage.razor", "Text[\"SaidRemoved\"")]
    [InlineData("Pages/GroupPage.razor", "Groups.SaidNext = Text[\"SaidLeft\"")]
    [InlineData("Pages/GroupPage.razor", "Groups.SaidNext = Text[\"SaidRemoved\"")]
    [InlineData("Pages/GroupsPage.razor", "_gone = said;")]
    [InlineData("Scanning/ProductPage.razor", "role=\"status\">@Arrived<")]
    [InlineData("Components/WeekMealForm.razor", "class=\"shopping-amount\" role=\"status\"")]
    [InlineData("Pages/ShoppingPage.razor", "class=\"shopping-amount\" role=\"status\"")]
    public void Change_ThatOnlyShows_IsSaid(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    [Theory]
    [InlineData("Components/ReminderSettings.razor")]
    [InlineData("Components/InviteSettings.razor")]
    public void Settings_ProblemFoundOnOpening_IsNoAlert(string file)
    {
        var source = Source(file);
        // The role comes from WarningNotice's Alert parameter: an alert only after a press, no role when the page
        // finds the problem itself.
        Assert.Contains("Alert=\"@(_pressed ? true : null)\"", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Alert=\"true\"", source, StringComparison.Ordinal);
    }

    // The time changes each second, so it stands beside the link and outside the button's name.
    [Theory]
    [InlineData("Layout/StepTimerBar.razor", "Text[\"TimerBarRow\", timer.RecipeName, key.Step]</a>")]
    [InlineData("Scanning/ProductTimerRow.razor", "@Timer.RecipeName</a>")]
    [InlineData("Components/CookingOverview.razor", "<span class=\"cook-row-state\" aria-hidden=\"true\">@state</span>")]
    public void Timer_NameOfItsControl_LeavesOutTheTime(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    [Fact]
    public void SignIn_CodeField_IsDescribedByWhereTheCodeWent()
    {
        var form = Source("Components/SignInForm.razor");
        Assert.Contains("id=\"sign-in-sent\">@CodeSentSentence()", form, StringComparison.Ordinal);
        Assert.Contains("(null, null) => \"sign-in-sent\"", form, StringComparison.Ordinal);
    }

    [Fact]
    public void SignIn_AfterAFailedMail_HidesWhereTheCodeWent_AndDescribesTheCodeFieldByTheError()
    {
        var form = Source("Components/SignInForm.razor");
        Assert.Matches(@"@if \(_mailError is null\)\s*\{\s*<p class=""sign-in-text"" id=""sign-in-sent"">", form);
        Assert.Contains("(null, not null) => \"sign-in-mail-error\"", form, StringComparison.Ordinal);
        Assert.Contains("_ => \"sign-in-code-error sign-in-mail-error\"", form, StringComparison.Ordinal);
    }

    // Buttons and links that repeat on a page carry what they act on in their name (WCAG 2.4.6).
    [Theory]
    [InlineData("Components/VariationSteps.razor", "aria-label=\"@Text[\"Named\", Text[\"VariationRemoveStep\"], label]")]
    [InlineData("Components/VariationSteps.razor", "aria-label=\"@Text[\"VariationReplaceStep\", number, Label]\"")]
    [InlineData("Components/VariationSteps.razor", "aria-label=\"@Text[\"VariationAddStep\", Label]\"")]
    [InlineData("Components/VariationPicker.razor", "aria-label=\"@Text[\"Named\", Text[\"Edit\"], picked.Variation.Name]\"")]
    [InlineData("Components/StepCard.razor", "Text[\"Named\"")]
    [InlineData("Components/ImportJobCards.razor", "Text[\"Named\", Words[\"JobTryAgain\"], NameOf(job)]")]
    [InlineData("Pages/GroupPage.razor", "@(\": \" + Text[\"GroupNameLabel\"])")]
    [InlineData("Pages/GroupPage.razor", "@(\": \" + Text[\"GroupFoodRulesTitle\"])")]
    [InlineData("Pages/TranslationPage.razor", "aria-label=\"@Text[\"Named\", Text[\"TranslationUseMachine\"], Label(kind, model.Field.Key)]\"")]
    public void RepeatedControl_IsNamedByWhatItActsOn(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    // A name or text in the recipe's language or in a second language is read with that voice (WCAG 3.1.2).
    [Theory]
    [InlineData("Components/WeekMealRow.razor", "lang=\"@NameLang\"")]
    [InlineData("Pages/WeekPage.razor", "Lang=\"@")]
    [InlineData("Pages/ShoppingPage.razor", "lang=\"@NameLang(")]
    [InlineData("Pages/RecipePage.razor", "<NameInSentence")]
    [InlineData("Pages/ContributedVariationPage.razor", "RecipeText.NameLang(_recipeName, _originalName, _recipeLanguage)")]
    [InlineData("Pages/People.razor", "<span lang=\"nl\">")]
    [InlineData("Pages/SwapsPage.razor", "<span lang=\"nl\">")]
    [InlineData("Components/IngredientAdminFields.razor", "lang=\"en\"")]
    [InlineData("Components/StepText.razor", "lang=\"@AppLang\"")]
    [InlineData("Components/VariationPicker.razor", "Lang=\"@ContributedLang(asked)\"")]
    [InlineData("Pages/ContributedVariationPage.razor", "Language=\"@_recipeLanguage\"")]
    [InlineData("Pages/WeekPage.razor", "<span lang=\"@LangOfName(name)\">")]
    [InlineData("Pages/ShoppingPage.razor", "<span lang=\"@VariationNameLang(id)\">")]
    [InlineData("Pages/RecipePage.Actions.cs", "Lang = variation?.Lang")]
    [InlineData("Pages/TranslationPage.razor", "lang=\"@RecipeText.LangFor(_page.TargetLanguage)\"")]
    [InlineData("Layout/ShortMessageBar.razor", "Lang=\"@message.Lang\"")]
    public void TextInAnotherLanguage_IsMarked(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    // The Tab key leaves the field, so its suggestions close; a mouse press does not close them.
    [Theory]
    [InlineData("Components/IngredientForm.razor")]
    [InlineData("Components/IngredientFilterPicker.razor")]
    public void IngredientSuggestions_CloseOnTab(string file) =>
        Assert.Matches("key\\.Key == \"Tab\"\\)\\s*\\{\\s*_open = false;", Source(file));

    // The first field of the week form (the picked day), and ids that differ between two week forms.
    [Theory]
    [InlineData("Components/WeekDayPick.razor", "data-sheet-focus=\"@(day == Day ? \"\" : null)\"")]
    [InlineData("Components/WeekDayPick.razor", "id=\"week-day@(IdSuffix)\"")]
    public void Form_HoldsItsFocusAndIds(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    // A button that is off without a connection names the reason as its description (WCAG 3.3.2).
    [Theory]
    [InlineData("Pages/ImportPage.razor", "aria-describedby=\"@(TabIsOff ? $\"import-{TabKey}-offline\" : null)\"")]
    [InlineData("Pages/Editor/EditBasics.razor", "\"edit-delete-offline\"")]
    [InlineData("Pages/Editor/EditBasics.razor", "OffNote=\"@(Api.IsUnreachable ? \"edit-offline\" : null)\"")]
    [InlineData("Scanning/ScanBoxField.razor", "aria-describedby=\"@OffNote\"")]
    [InlineData("Components/PhotoField.razor", "aria-describedby=\"@Described(Disabled)\"")]
    public void Control_OffWithoutAConnection_IsDescribed(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    [Fact]
    public void ErrorBar_IsAnAlert() =>
        Assert.Contains("<div id=\"blazor-error-ui\" role=\"alert\">", Source("wwwroot/index.html"), StringComparison.Ordinal);

    private static string Source(string file) => File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", file));
}
