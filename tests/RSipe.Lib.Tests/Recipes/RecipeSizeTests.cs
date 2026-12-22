using System.Net.Http.Json;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>The size rule: the body of a save, counted the way the client sends it, stays at or under 1,000,000 bytes.</summary>
public sealed class RecipeSizeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RecipeSave Small(string name, string description, string step) => SizedRecipes.Recipe(2_000) with
    {
        Name = name,
        Description = description,
        Steps = [new RecipeStep(step, 5, false)],
    };

    [Theory]
    [InlineData("Chicken satay", "Sweet and spicy.", "Cook the rice.")]
    [InlineData("Crème brûlée", "Een klassieker: crème, suiker & eieren <3 + \"vanille\"", "Kook de melk met de vanille, de pit van 1 vanillestok.")]
    [InlineData("Taco 🌮", "Friday 🎉🎉", "Add the 🌶️ and the 🧀, then serve 😋.")]
    public async Task BodyBytes_Recipe_EqualsTheLengthOfTheBodyTheClientSends(string name, string description, string step)
    {
        var save = Small(name, description, step);

        var sent = await JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave).ReadAsByteArrayAsync(Token);

        Assert.Equal(sent.Length, RecipeRules.BodyBytes(save));
    }

    [Fact]
    public async Task BodyBytes_ContributedVariation_EqualsTheLengthOfTheBodyTheClientSends()
    {
        var save = new ContributedVariationSave(3, "Vegan 🌱", [], [new RecipeVariationStep("Gebruik de crème niet.", null, false, null, -1)], VariationCode.Vegan, "nl");

        var sent = await JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave).ReadAsByteArrayAsync(Token);

        Assert.Equal(sent.Length, RecipeRules.BodyBytes(save));
    }

    [Theory]
    [InlineData("a", 1)]
    [InlineData("é", 6)]
    [InlineData("\"", 6)]
    [InlineData("<", 6)]
    [InlineData("+", 6)]
    [InlineData("🌮", 12)]
    public void BodyBytes_OneCharacterMore_AddsItsEscapedLength(string text, int bytes)
    {
        var without = RecipeRules.BodyBytes(Small("Soup", "", "Stir."));
        var with = RecipeRules.BodyBytes(Small("Soup", text, "Stir."));

        Assert.Equal(bytes, with - without);
    }

    [Theory]
    [InlineData(1_000_000, false)]
    [InlineData(1_000_001, true)]
    public void CheckSave_AroundTheBudget_RefusesOnlyOverIt(long bytes, bool tooBig)
    {
        var save = SizedRecipes.Recipe(bytes);

        Assert.Equal(bytes, RecipeRules.BodyBytes(save));
        Assert.Equal(tooBig ? [new RuleError("recipe", RecipeRule.TooBig)] : [], RecipeRules.CheckSave(save).Where(error => error.Rule == RecipeRule.TooBig));
    }

    [Fact]
    public void CheckSave_OverTheBudgetOnly_HasOneErrorOnTheWholeRecipe()
    {
        // 1,000,001 bytes, built to keep every field rule, so the size is the one rule broken.
        var errors = RecipeRules.CheckSave(SizedRecipes.Recipe(1_000_001));

        Assert.Equal(new RuleError("recipe", RecipeRule.TooBig), Assert.Single(errors));
    }

    [Fact]
    public void CheckPublish_OverTheBudget_RefusesToo()
    {
        var save = SizedRecipes.Recipe(1_000_001);

        Assert.Contains(new RuleError("recipe", RecipeRule.TooBig), RecipeRules.CheckPublish(save));
    }

    [Theory]
    [InlineData(1_000_000, false)]
    [InlineData(1_000_001, true)]
    public void CheckContributed_AroundTheBudget_RefusesOnlyOverIt(long bytes, bool tooBig)
    {
        var save = SizedRecipes.Contributed(bytes);

        Assert.Equal(bytes, RecipeRules.BodyBytes(save));
        Assert.Equal(
            tooBig ? [new RuleError("recipe", RecipeRule.TooBig)] : [],
            RecipeRules.CheckContributed(save, 1, 1, []).Where(error => error.Rule == RecipeRule.TooBig));
    }

    [Fact]
    public void CheckSave_ARecipeNearTheBudgetOfNonAsciiText_IsCountedByItsEscapedBytes()
    {
        // 49 steps of 2000 'é' in each of 3 variations: 3 x 49 x 2000 x 6 = 1,764,000 bytes, over the budget though only 294,000 characters.
        var steps = Enumerable.Range(0, 49).Select(_ => new RecipeVariationStep(new string('é', 2000), null, false, null, -1)).ToList();
        var save = SizedRecipes.Recipe(2_000) with
        {
            Variations = [.. Enumerable.Range(1, 3).Select(number => new RecipeVariationSave($"Variation {number}", [], steps))],
        };

        Assert.Equal(new RuleError("recipe", RecipeRule.TooBig), Assert.Single(RecipeRules.CheckSave(save)));
    }

    [Fact]
    public void CheckSave_WorstCaseImportDraft_StaysUnderTheBudget()
    {
        // Every import limit at its top, all text non-ASCII: 100 lines, 50 steps of 2000 characters, the longest name and description.
        var lines = Enumerable.Range(0, RecipeRules.IngredientsMax + 5)
            .Select(_ => new ImportedLine(new string('é', 200) + " (" + new string('é', 300) + ")", new string('é', 100)))
            .ToList();
        var steps = Enumerable.Range(0, RecipeRules.StepsMax + 5).Select(_ => new string('é', 2500)).ToList();
        var imported = new ImportedRecipe(
            new string('é', 200), new string('é', 3000), 4, 60, new string('é', 200), "https://example.com/" + new string('é', 600), lines, steps);

        var draft = ImportDraftBuilder.Build(imported, [], new Dictionary<int, int>(), "en");
        var save = SaveOf(draft);

        // The test is a real worst case: every field is at its limit.
        Assert.Equal(RecipeRules.IngredientsMax, draft.Lines.Count);
        Assert.All(draft.Lines, line => Assert.Equal((RecipeRules.IngredientNameMax, RecipeRules.SectionMax, RecipeRules.NoteMax), (line.NewName.Length, line.Section!.Length, line.Note.Length)));
        Assert.Equal(RecipeRules.StepsMax, draft.Steps.Count);
        Assert.All(draft.Steps, step => Assert.Equal(RecipeRules.StepTextMax, step.Length));
        Assert.Equal(RecipeRules.NameMax, draft.Name.Length);
        Assert.Equal(RecipeRules.DescriptionMax, draft.Description.Length);
        Assert.DoesNotContain(RecipeRules.CheckSave(save), error => error.Rule == RecipeRule.TooBig);
        Assert.InRange(RecipeRules.BodyBytes(save), 500_000, RecipeRules.BodyMax);
    }

    // The save the editor makes from an import draft: the lines by their typed name, the steps as they are.
    private static RecipeSave SaveOf(ImportDraft draft) => new(
        draft.Name,
        draft.Description,
        RecipeTypes.Dinner,
        draft.YieldAmount,
        YieldUnit.People,
        draft.ReadyInMinutes,
        StepLayout.OneList,
        draft.SourceKind,
        draft.SourceName,
        null,
        draft.SourceLink,
        0,
        [.. draft.Lines.Select(line => new RecipeIngredientSave(line.Amount, line.Unit, line.Ingredient?.Id, line.NewName, "en", line.Section, line.Note, false))],
        [.. draft.Steps.Select(step => new RecipeStep(step, null, false))]);
}
