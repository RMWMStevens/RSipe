using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The editor's language: where it starts, what a save carries, and what the lines of a new ingredient name.</summary>
public sealed class RecipeLanguageDraftTests
{
    private static RecipeDetails Recipe(string? language) => new(
        5, "Soep", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
        SourceKind.Own, null, null, null, false, true, "Ann", 3,
        [new RecipeIngredientLine(1m, Unit.Piece, new IngredientName(1, "ui", null, "onion", null), null, null, false)],
        [new RecipeStep("Snijd de ui.", null, false)], [], [],
        Language: language);

    private static ImportDraft Imported(string? language) => new(
        "Cake", "", 4, null, SourceKind.Own, "", "",
        [new ImportDraftLine(null, Unit.None, null, "pompoenpitten", null, "", false)], ["Bak."], new ImportReport(1, 1, 0, 0), language);

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Load_ARecipeWithALanguage_KeepsItAndSavesIt(string language)
    {
        var editor = new RecipeEditor();
        editor.Load(Recipe(language));

        var (save, errors) = editor.ToSave();

        Assert.Empty(errors);
        Assert.Equal(language, editor.Draft!.Language);
        Assert.Equal(language, save.Language);
    }

    [Fact]
    public void Load_ARecipeWithoutALanguageAndNoClearWords_StartsWithTheAppsLanguage()
    {
        var editor = new RecipeEditor();
        editor.Load(Recipe(null));

        Assert.Equal(RecipeText.Language, editor.Draft!.Language);
        Assert.Equal(RecipeText.Language, editor.ToSave().Save.Language);
    }

    [Theory]
    [InlineData("Cut the onion and put it in the pan. Cook until the onion is soft and add the salt.", "en")]
    [InlineData("Snijd de ui en doe hem in de pan. Bak tot de ui zacht is en voeg het zout toe.", "nl")]
    public void Load_ARecipeWithoutALanguage_GuessesItFromItsSteps(string step, string expected)
    {
        var editor = new RecipeEditor();
        editor.Load(Recipe(null) with { Steps = [new RecipeStep(step, null, false)] });

        Assert.Equal(expected, editor.Draft!.Language);
    }

    [Fact]
    public void StartNew_StartsWithTheAppsLanguage()
    {
        var editor = new RecipeEditor();
        editor.StartNew();

        Assert.Equal(RecipeText.Language, editor.Draft!.Language);
    }

    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("en", "en")]
    public void StartImported_TheImportsLanguage_BecomesTheDrafts(string language, string expected)
    {
        var editor = new RecipeEditor();
        editor.StartImported(Imported(language));

        Assert.Equal(expected, editor.Draft!.Language);
    }

    [Fact]
    public void StartImported_NoLanguageFound_KeepsTheAppsLanguage()
    {
        var editor = new RecipeEditor();
        editor.StartImported(Imported(null));

        Assert.Equal(RecipeText.Language, editor.Draft!.Language);
    }

    [Fact]
    public void ToSave_ANewIngredient_NamesTheDraftsLanguage()
    {
        var editor = new RecipeEditor();
        editor.StartImported(Imported("nl"));
        editor.Draft!.Language = "en";

        var line = Assert.Single(editor.ToSave().Save.Ingredients);

        Assert.Equal(("pompoenpitten", "en"), (line.NewIngredientName, line.NewIngredientLanguage));
    }

    [Fact]
    public void ContributedDraft_Of_TakesTheVariationsLanguageElseTheRecipesElseTheApps()
    {
        var own = new ContributedVariation(12, "Bo", true, true, false, new RecipeVariation("Extra", [], []), [], "en");

        Assert.Equal("en", ContributedDraft.Of(Recipe("nl"), own).Draft.Language);
        Assert.Equal("nl", ContributedDraft.Of(Recipe("nl"), null).Draft.Language);
        Assert.Equal(RecipeText.Language, ContributedDraft.Of(Recipe(null), null).Draft.Language);
    }

    [Fact]
    public void ContributedDraft_ToSave_CarriesTheLanguage()
    {
        var draft = ContributedDraft.Of(Recipe("nl"), null);
        draft.Draft.Language = "en";

        Assert.Equal("en", draft.ToSave().Save.Language);
    }
}
