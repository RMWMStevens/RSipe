using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The editor's variations point at the recipe's lines and steps by object, and the save by position.
/// These tests follow a draft through load, edits and save.
/// </summary>
public sealed class VariationDraftTests
{
    private static readonly IngredientName Soy = new(1, "sojasaus", null, "soy sauce", null);
    private static readonly IngredientName Chicken = new(2, "kip", null, "chicken", null);
    private static readonly IngredientName Rice = new(3, "rijst", null, "rice", null);
    private static readonly IngredientName Tofu = new(4, "tofu", null, "tofu", null);

    private static RecipeIngredientLine Line(IngredientName name, decimal? amount = 100m, string? section = null) =>
        new(amount, Unit.Gram, name, section, null, false);

    private static RecipeDetails Satay(StepLayout layout, IReadOnlyList<RecipeStep> steps, params RecipeVariation[] variations) => new(
        5, "Satay", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, layout,
        SourceKind.Own, null, null, null, false, true, "Ann", 3,
        [Line(Soy), Line(Chicken), Line(Rice)], steps, variations, []);

    private static RecipeEditor Editor(RecipeDetails recipe)
    {
        var editor = new RecipeEditor();
        editor.Load(recipe);
        return editor;
    }

    private static (RecipeSave Save, IReadOnlyList<RuleError> Errors) Save(RecipeEditor editor) => editor.ToSave("en");

    private static IReadOnlyList<RecipeVariationSave> Variations(RecipeEditor editor) => Save(editor).Save.Variations ?? throw new InvalidOperationException("The save has no variations.");

    [Fact]
    public void ToSave_PrepFirstLayout_KeepsEveryPositionAfterThePrepStepsMoveForward()
    {
        // Stored order: cook, prep, cook. The editor lists the prep step first; the positions of the variation follow the steps.
        RecipeStep[] steps = [new("Cook the chicken.", null, false), new("Cut the chicken.", null, true), new("Serve.", null, false)];
        var vegan = new RecipeVariation(
            "Vegan",
            [new(VariationChangeKind.Replace, 1, Line(Tofu))],
            [new("Fry the tofu.", 5, false, 0, null), new("Add lime.", null, false, null, 2)]);
        var editor = Editor(Satay(StepLayout.PrepFirst, steps, vegan));

        var draft = editor.Draft!;
        Assert.Equal(["Cut the chicken.", "Cook the chicken.", "Serve."], draft.Steps.Select(step => step.Text));
        var (save, errors) = Save(editor);

        Assert.Empty(errors);
        var variation = Assert.Single(save.Variations!);
        Assert.Equal(1, variation.Changes[0].FromLine);
        // "Fry the tofu." replaces "Cook the chicken.", now the second step; "Add lime." follows "Serve.", now the third.
        Assert.Equal(1, variation.Steps[0].ReplacesStep);
        Assert.Equal(2, variation.Steps[1].AfterStep);
    }

    [Fact]
    public void ToSave_ALoadedVariation_KeepsItsCode()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Cook.", null, false)], new RecipeVariation("Hot", [new(VariationChangeKind.LeaveOut, 1, null)], [], VariationCode.Spicy)));

        Assert.Equal(VariationCode.Spicy, editor.Draft!.Variations[0].Code);
        Assert.Equal(VariationCode.Spicy, Assert.Single(Variations(editor)).Code);
    }

    [Fact]
    public void ToSave_APickedCode_IsSaved()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Cook.", null, false)], new RecipeVariation("Hot", [new(VariationChangeKind.LeaveOut, 1, null)], [])));

        editor.Draft!.Variations[0].Code = VariationCode.GlutenFree;

        Assert.Equal(VariationCode.GlutenFree, Assert.Single(Variations(editor)).Code);
    }

    [Fact]
    public void ToSave_VariationStepBeforeTheFirstStep_GivesMinusOne()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Cook.", null, false)], new RecipeVariation("Vegan", [new(VariationChangeKind.LeaveOut, 1, null)], [new("Start.", null, false, null, -1)])));

        var variation = Assert.Single(Variations(editor));

        Assert.Equal(-1, variation.Steps[0].AfterStep);
        Assert.Null(variation.Steps[0].ReplacesStep);
    }

    [Fact]
    public void ToSave_LineMoved_ChangeFollowsTheLine()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Cook.", null, false)], new RecipeVariation("Vegan", [new(VariationChangeKind.LeaveOut, 1, null)], [])));
        var draft = editor.Draft!;
        var chicken = draft.Lines[1];

        draft.Lines.RemoveAt(1);
        draft.Lines.Insert(0, chicken);

        Assert.Equal(0, Variations(editor)[0].Changes[0].FromLine);
    }

    [Fact]
    public void ToSave_StepMoved_VariationStepsFollowTheStep()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("One.", null, false), new("Two.", null, false), new("Three.", null, false)],
            new RecipeVariation("Quick", [new(VariationChangeKind.LeaveOut, 0, null)], [new("Two, quick.", null, false, 1, null), new("Four.", null, false, null, 2)])));
        var draft = editor.Draft!;
        var two = draft.Steps[1];

        draft.Steps.RemoveAt(1);
        draft.Steps.Insert(0, two);

        var steps = Variations(editor)[0].Steps;
        Assert.Equal(0, steps[0].ReplacesStep);
        Assert.Equal(2, steps[1].AfterStep);
    }

    private static readonly IngredientName Lime = new(5, "limoen", null, "lime", null);

    private static RecipeVariation LimeVariation(string name, params RecipeVariationStep[] steps) =>
        new(name, [new(VariationChangeKind.Add, null, Line(Lime))], steps);

    [Fact]
    public void CheckVariationCoverage_AnAddedIngredientNoStepNames_NamesTheVariation()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Mix the soy sauce, the chicken and the rice.", null, false)],
            LimeVariation("Fresh")));

        var error = Assert.Single(editor.Draft!.CheckVariationCoverage("en"));

        Assert.Equal(new RuleError("variations[0].steps.ingredients", RecipeRule.NeedsIngredientsInSteps), error);
    }

    [Fact]
    public void CheckVariationCoverage_AStepOfTheVariationNamesIt_ReportsNothing()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Mix the soy sauce, the chicken and the rice.", null, false)],
            LimeVariation("Fresh", new RecipeVariationStep("Squeeze the lime over it.", null, false, null, 0))));

        Assert.Empty(editor.Draft!.CheckVariationCoverage("en"));
    }

    [Fact]
    public void CheckVariationCoverage_EachVariationIsCheckedWithItsOwnChangesAndSteps()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Mix the soy sauce, the chicken and the rice.", null, false)],
            LimeVariation("Fresh", new RecipeVariationStep("Squeeze the lime over it.", null, false, null, 0)),
            LimeVariation("Sour")));

        var error = Assert.Single(editor.Draft!.CheckVariationCoverage("en"));

        Assert.Equal("variations[1].steps.ingredients", error.Field);
    }

    [Fact]
    public void CoverageByTab_TheRecipeThenEachVariation_NamesWhatEachTabsStepsLeaveOut()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Mix the soy sauce and the rice.", null, false)],
            LimeVariation("Fresh", new RecipeVariationStep("Squeeze the lime over it.", null, false, null, 0)),
            LimeVariation("Sour")));

        var tabs = editor.Draft!.CoverageByTab("en");

        Assert.Equal(3, tabs.Count);
        Assert.Equal(["chicken"], tabs[0].Where(chip => !chip.Named).Select(chip => chip.Name));
        Assert.Equal(["chicken"], tabs[1].Where(chip => !chip.Named).Select(chip => chip.Name));
        Assert.Equal(["chicken", "lime"], tabs[2].Where(chip => !chip.Named).Select(chip => chip.Name));
    }

    [Fact]
    public void CoverageByTab_AnIngredientOnTwoLines_ShowsOnce()
    {
        var recipe = Satay(StepLayout.OneList, [new("Mix the rice.", null, false)]) with { Ingredients = [Line(Soy), Line(Chicken), Line(Soy, section: "Sauce")] };

        var chips = Editor(recipe).Draft!.CoverageByTab("en")[0];

        Assert.Equal(["soy sauce", "chicken"], chips.Select(chip => chip.Name));
    }

    [Fact]
    public void CoverageByTab_TypingAMissingNameIntoAStep_LeavesTheList()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Mix the soy sauce and the rice.", null, false)]));
        var draft = editor.Draft!;
        Assert.Equal(["chicken"], draft.CoverageByTab("en")[0].Where(chip => !chip.Named).Select(chip => chip.Name));

        draft.Steps[0].Text += " Add the chicken.";

        Assert.DoesNotContain(draft.CoverageByTab("en")[0], chip => !chip.Named);
    }

    [Fact]
    public void CopyFrom_LineThatAVariationChanges_KeepsTheChange()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Cook.", null, false)], new RecipeVariation("Vegan", [new(VariationChangeKind.Replace, 1, Line(Tofu))], [])));
        var draft = editor.Draft!;
        var edited = draft.Lines[1].Copy();
        edited.AmountText = "250";

        draft.Lines[1].CopyFrom(edited);

        var change = Assert.Single(Variations(editor)[0].Changes);
        Assert.Equal(1, change.FromLine);
        Assert.Equal(250m, draft.Lines[1].Amount);
    }

    [Fact]
    public void RemoveLine_LineThatVariationsChange_DropsTheirChangesAndMovesTheOthers()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Cook.", null, false)],
            new RecipeVariation("Vegan", [new(VariationChangeKind.LeaveOut, 1, null), new(VariationChangeKind.LeaveOut, 2, null)], [])));
        var draft = editor.Draft!;

        draft.RemoveLine(draft.Lines[1]);

        var changes = Variations(editor)[0].Changes;
        Assert.Equal(1, Assert.Single(changes).FromLine);
        Assert.Equal(["sojasaus", "rijst"], draft.Lines.Select(line => line.Ingredient!.NameNl));
    }

    [Fact]
    public void MoveAddedLines_SectionRenamed_AddedLinesFollowAndOthersStay()
    {
        var draft = DraftWithAddedLines();
        var sauce = draft.Variations[0].Changes[0].To!;
        var side = draft.Variations[0].Changes[1].To!;

        draft.MoveAddedLines("Sauce", "Dressing");

        Assert.Equal("Dressing", sauce.Section);
        Assert.Equal("Side", side.Section);
    }

    [Fact]
    public void MoveAddedLines_SectionRemoved_AddedLinesTakeTheGivenSection()
    {
        var draft = DraftWithAddedLines();
        var sauce = draft.Variations[0].Changes[0].To!;

        draft.MoveAddedLines("Sauce", "Main");

        Assert.Equal("Main", sauce.Section);
    }

    private static RecipeDraft DraftWithAddedLines() => Editor(Satay(
        StepLayout.OneList,
        [new("Cook.", null, false)],
        new RecipeVariation("Vegan", [new(VariationChangeKind.Add, null, Line(Tofu, section: "Sauce")), new(VariationChangeKind.Add, null, Line(Rice, section: "Side"))], []))).Draft!;

    [Fact]
    public void VariationsChanging_NamesTheVariationsWithAChangeOfTheLine()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Cook.", null, false)],
            new RecipeVariation("Vegan", [new(VariationChangeKind.LeaveOut, 1, null)], []),
            new RecipeVariation("Quick", [new(VariationChangeKind.LeaveOut, 2, null)], [])));
        var draft = editor.Draft!;

        Assert.Equal(["Vegan"], draft.VariationsChanging(draft.Lines[1]));
        Assert.Empty(draft.VariationsChanging(draft.Lines[0]));
    }

    [Fact]
    public void RemoveStep_StepThatAVariationReplaces_ReplacingStepGoesAfterTheStepBefore()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("One.", null, false), new("Two.", null, false), new("Three.", null, false)],
            new RecipeVariation("Quick", [new(VariationChangeKind.LeaveOut, 0, null)], [new("Two, quick.", null, false, 1, null), new("After two.", null, false, null, 1)])));
        var draft = editor.Draft!;

        draft.RemoveStep(draft.Steps[1]);

        var steps = Variations(editor)[0].Steps;
        Assert.Equal(["Two, quick.", "After two."], steps.Select(step => step.Text));
        Assert.All(steps, step => Assert.Null(step.ReplacesStep));
        Assert.All(steps, step => Assert.Equal(0, step.AfterStep));
    }

    [Fact]
    public void RemoveStep_TheFirstStep_PutsTheVariationStepsBeforeTheFirst()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("One.", null, false), new("Two.", null, false)],
            new RecipeVariation("Quick", [new(VariationChangeKind.LeaveOut, 0, null)], [new("One, quick.", null, false, 0, null)])));
        var draft = editor.Draft!;

        draft.RemoveStep(draft.Steps[0]);

        var step = Assert.Single(Variations(editor)[0].Steps);
        Assert.Equal(-1, step.AfterStep);
    }

    [Fact]
    public void ReadBaseSteps_ShowsTheStepsAsTheVariationReadsThem()
    {
        var editor = Editor(Satay(
            StepLayout.OneList,
            [new("Fry the chicken in a pan.", null, false), new("Serve with the rice.", null, false), new("Taste the soy sauce.", null, false)],
            new RecipeVariation("Vegan", [new(VariationChangeKind.Replace, 1, Line(Tofu))], [])));
        var draft = editor.Draft!;

        var steps = draft.ReadBaseSteps(draft.Variations[0], "en");

        Assert.Equal("Fry the tofu in a pan.", steps[0]!.Step.Text);
        Assert.Equal("Serve with the rice.", steps[1]!.Step.Text);
        Assert.Equal("Taste the soy sauce.", steps[2]!.Step.Text);
    }

    [Fact]
    public void ReadBaseSteps_TwoNewIngredientsTypedInTheEditor_AreKeptApart()
    {
        var editor = Editor(Satay(StepLayout.OneList, [new("Fry the chicken. Add the rice.", null, false)], new RecipeVariation("Mixed", [new(VariationChangeKind.Replace, 1, Line(Tofu)), new(VariationChangeKind.Replace, 2, Line(Tofu))], [])));
        var draft = editor.Draft!;
        foreach (var change in draft.Variations[0].Changes)
        {
            change.To!.Ingredient = null;
        }

        draft.Variations[0].Changes[0].To!.NewName = "seitan";
        draft.Variations[0].Changes[1].To!.NewName = "quinoa";

        var step = Assert.Single(draft.ReadBaseSteps(draft.Variations[0], "en"))!;

        Assert.Equal("Fry the seitan. Add the quinoa.", step.Step.Text);
    }
}
