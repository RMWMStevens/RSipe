using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeRulesTests
{
    private static RecipeSave Valid() => new(
        "Chicken satay with rice",
        "Sweet and spicy chicken.",
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.PrepFirst,
        SourceKind.Own,
        null,
        null,
        null,
        1,
        [new RecipeIngredientSave(600m, Unit.Gram, 1, null, null, null, "in cubes", false)],
        [new RecipeStep("Cook the rice.", 12, false)]);

    [Fact]
    public void CheckPublish_ValidRecipe_HasNoErrors()
    {
        Assert.Empty(RecipeRules.CheckPublish(Valid()));
    }

    [Theory]
    [InlineData("", RecipeRule.Required)]
    [InlineData("   ", RecipeRule.Required)]
    [InlineData("\u200B\u200B", RecipeRule.Required)]
    [InlineData("\u00AD\u0301", RecipeRule.Required)]
    [InlineData("Line\nbreak", RecipeRule.ControlCharacters)]
    public void CheckSave_BadName_ReportsName(string name, RecipeRule rule)
    {
        var errors = RecipeRules.CheckSave(Valid() with { Name = name });

        Assert.Equal(new RuleError("name", rule), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_NameAtLimits_IsChecked()
    {
        Assert.Empty(RecipeRules.CheckSave(Valid() with { Name = new string('a', 120) }));
        Assert.Equal(new RuleError("name", RecipeRule.TooLong), Assert.Single(RecipeRules.CheckSave(Valid() with { Name = new string('a', 121) })));
    }

    [Fact]
    public void CheckSave_DescriptionTooLong_ReportsDescription()
    {
        Assert.Empty(RecipeRules.CheckSave(Valid() with { Description = new string('a', 2000) }));
        Assert.Equal(new RuleError("description", RecipeRule.TooLong), Assert.Single(RecipeRules.CheckSave(Valid() with { Description = new string('a', 2001) })));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void CheckSave_YieldOutOfRange_ReportsYield(int yieldAmount)
    {
        var errors = RecipeRules.CheckSave(Valid() with { YieldAmount = yieldAmount });

        Assert.Equal(new RuleError("yieldAmount", RecipeRule.OutOfRange), Assert.Single(errors));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100000.01)]
    public void CheckSave_AmountOutOfRange_ReportsLine(double amount)
    {
        var line = new RecipeIngredientSave((decimal)amount, Unit.Gram, 1, null, null, null, null, false);

        var errors = RecipeRules.CheckSave(Valid() with { Ingredients = [line, line] });

        Assert.Contains(new RuleError("ingredients[1].amount", RecipeRule.OutOfRange), errors);
    }

    [Fact]
    public void CheckSave_AmountAtLimitAndMissing_IsAllowed()
    {
        var atLimit = new RecipeIngredientSave(100000m, Unit.Gram, 1, null, null, null, null, false);
        var toTaste = new RecipeIngredientSave(null, Unit.None, 1, null, null, null, "to taste", false);

        Assert.Empty(RecipeRules.CheckSave(Valid() with { Ingredients = [atLimit, toTaste] }));
    }

    [Fact]
    public void CheckSave_TooManyLinesAndSteps_ReportsLists()
    {
        var line = new RecipeIngredientSave(1m, Unit.Piece, 1, null, null, null, null, false);
        var step = new RecipeStep("Stir.", null, false);

        var errors = RecipeRules.CheckSave(Valid() with
        {
            Ingredients = Enumerable.Repeat(line, 101).ToArray(),
            Steps = Enumerable.Repeat(step, 51).ToArray(),
        });

        Assert.Contains(new RuleError("ingredients", RecipeRule.TooMany), errors);
        Assert.Contains(new RuleError("steps", RecipeRule.TooMany), errors);
        Assert.Empty(RecipeRules.CheckSave(Valid() with
        {
            Ingredients = Enumerable.Repeat(line, 100).ToArray(),
            Steps = Enumerable.Repeat(step, 50).ToArray(),
        }));
    }

    [Theory]
    [InlineData("", 10, RecipeRule.Required)]
    [InlineData("Stir.", -1, RecipeRule.OutOfRange)]
    [InlineData("Stir.", 1441, RecipeRule.OutOfRange)]
    public void CheckSave_BadStep_ReportsStep(string text, int minutes, RecipeRule rule)
    {
        var errors = RecipeRules.CheckSave(Valid() with { Steps = [new RecipeStep(text, minutes, false)] });

        Assert.Equal(rule, Assert.Single(errors).Rule);
        Assert.StartsWith("steps[0].", Assert.Single(errors).Field, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckSave_StepTextTooLong_ReportsStep()
    {
        var errors = RecipeRules.CheckSave(Valid() with { Steps = [new RecipeStep(new string('a', 2001), null, false)] });

        Assert.Equal(new RuleError("steps[0].text", RecipeRule.TooLong), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_WebsiteWithoutNameOrLink_ReportsBoth()
    {
        var errors = RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Website });

        Assert.Contains(new RuleError("sourceName", RecipeRule.Required), errors);
        Assert.Contains(new RuleError("sourceLink", RecipeRule.Required), errors);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/x")]
    [InlineData("https://")]
    [InlineData("https://exa mple.com")]
    [InlineData("example.com/satay")]
    public void CheckSave_LinkNotWeb_ReportsLink(string link)
    {
        var errors = RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Website, SourceName = "Satay Corner", SourceLink = link });

        Assert.Equal(new RuleError("sourceLink", RecipeRule.LinkNotWeb), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_LinkTooLong_ReportsLink()
    {
        var link = "https://example.com/" + new string('a', 481);

        var errors = RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Website, SourceName = "Satay Corner", SourceLink = link });

        Assert.Equal(new RuleError("sourceLink", RecipeRule.TooLong), Assert.Single(errors));
    }

    [Theory]
    [InlineData("https://example.com/satay")]
    [InlineData("HTTP://example.com")]
    public void CheckSave_WebLink_IsAllowed(string link)
    {
        Assert.Empty(RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Website, SourceName = "Satay Corner", SourceLink = link }));
    }

    [Fact]
    public void CheckSave_ProductNeedsBrandOnly()
    {
        Assert.Equal(
            new RuleError("sourceBrand", RecipeRule.Required),
            Assert.Single(RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Product, SourceName = "Lasagne" })));
        Assert.Empty(RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Product, SourceBrand = "Conimex" }));
    }

    [Fact]
    public void CheckSave_CopiedSource_IsNotAllowed()
    {
        var errors = RecipeRules.CheckSave(Valid() with { SourceKind = SourceKind.Copied });

        Assert.Equal(new RuleError("sourceKind", RecipeRule.UnknownValue), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_UnknownTypeBit_IsReported()
    {
        var errors = RecipeRules.CheckSave(Valid() with { Types = (RecipeTypes)1024 });

        Assert.Equal(new RuleError("types", RecipeRule.UnknownValue), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_UnknownSeasonBit_IsReported_AndNoSeasonsAtAllIsFine()
    {
        var errors = RecipeRules.CheckSave(Valid() with { Seasons = (RecipeSeasons)256 });

        Assert.Equal(new RuleError("seasons", RecipeRule.UnknownValue), Assert.Single(errors));
        Assert.Empty(RecipeRules.CheckPublish(Valid() with { Seasons = RecipeSeasons.None }));
        Assert.Empty(RecipeRules.CheckPublish(Valid() with { Seasons = RecipeSeasons.Summer | RecipeSeasons.Christmas }));
    }

    [Fact]
    public void CheckSave_NewIngredient_NeedsNameAndLanguage()
    {
        var line = new RecipeIngredientSave(1m, Unit.Piece, null, " ", "de", null, null, false);

        var errors = RecipeRules.CheckSave(Valid() with { Ingredients = [line] });

        Assert.Contains(new RuleError("ingredients[0].ingredient", RecipeRule.Required), errors);
        Assert.Contains(new RuleError("ingredients[0].newIngredientLanguage", RecipeRule.UnknownValue), errors);
    }

    [Fact]
    public void CheckSave_DraftWithoutTypeIngredientOrStep_IsAllowed()
    {
        Assert.Empty(RecipeRules.CheckSave(Valid() with { Types = RecipeTypes.None, Ingredients = [], Steps = [] }));
    }

    [Fact]
    public void CheckPublish_MissingTypeIngredientAndStep_ReportsEach()
    {
        var errors = RecipeRules.CheckPublish(Valid() with { Types = RecipeTypes.None, Ingredients = [], Steps = [] });

        Assert.Equal(
            [new RuleError("types", RecipeRule.NeedsType), new RuleError("ingredients", RecipeRule.NeedsIngredient), new RuleError("steps", RecipeRule.NeedsStep)],
            errors);
    }

    private static readonly CoverageIngredient Onion = CoverageIngredient.Of(new IngredientName(1, "ui", "uien", "onion", "onions"));
    private static readonly CoverageIngredient Garlic = CoverageIngredient.Of(new IngredientName(2, "knoflook", null, "garlic", null));

    [Fact]
    public void CheckCoverage_EveryIngredientNamed_HasNoErrors()
    {
        var steps = new[] { new RecipeStep("Snijd de uien.", null, true), new RecipeStep("Bak de knoflook.", 3, false) };

        Assert.Empty(RecipeRules.CheckCoverage([Onion, Garlic], steps));
    }

    [Fact]
    public void CheckCoverage_IngredientNamedInNoStep_ReportsTheRule()
    {
        var steps = new[] { new RecipeStep("Snijd de uien.", null, true) };

        var errors = RecipeRules.CheckCoverage([Onion, Garlic], steps);

        Assert.Equal(new RuleError("steps.ingredients", RecipeRule.NeedsIngredientsInSteps), Assert.Single(errors));
    }

    [Fact]
    public void CheckCoverage_NoSteps_LeavesItToNeedsStep()
    {
        Assert.Empty(RecipeRules.CheckCoverage([Onion], []));
        Assert.Contains(new RuleError("steps", RecipeRule.NeedsStep), RecipeRules.CheckPublish(Valid() with { Steps = [] }));
    }

    [Fact]
    public void CheckCoverage_NoIngredients_HasNoErrors()
    {
        Assert.Empty(RecipeRules.CheckCoverage([], [new RecipeStep("Roer.", null, false)]));
    }

    [Theory]
    [InlineData("...")]
    [InlineData("…")]
    public void CheckSave_NewIngredientNameWithAGap_IsRefusedEvenForADraft(string gap)
    {
        var line = new RecipeIngredientSave(200m, Unit.Gram, null, gap, "en", null, null, false);

        var errors = RecipeRules.CheckSave(Valid() with { Ingredients = [line] });

        Assert.Contains(new RuleError("ingredients[0].ingredient", RecipeRule.HasGap), errors);
    }

    [Fact]
    public void CheckSave_GapInAChangeLinesNewIngredientName_IsRefused()
    {
        var variation = new RecipeVariationSave(
            "Vegetarian",
            [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(200m, Unit.Gram, null, "...", "en", null, null, false))],
            []);

        var errors = RecipeRules.CheckSave(Valid() with { Variations = [variation] });

        Assert.Contains(new RuleError("variations[0].changes[0].to.ingredient", RecipeRule.HasGap), errors);
    }

    [Fact]
    public void CheckSave_GapInADraftsTextFields_Passes()
    {
        var save = Valid() with
        {
            Name = "Satay ...",
            Description = "Sweet …",
            Ingredients = [new RecipeIngredientSave(600m, Unit.Gram, 1, null, null, "For the sauce ...", "in cubes …", false)],
            Steps = [new RecipeStep("Cook the rice ...", 12, false)],
        };

        Assert.DoesNotContain(RecipeRules.CheckSave(save), error => error.Rule == RecipeRule.HasGap);
    }

    [Fact]
    public void CheckPublish_GapInTheNameDescriptionLinesAndSteps_ReportsEachField()
    {
        var save = Valid() with
        {
            Name = "Satay ...",
            Description = "Sweet …",
            Ingredients = [new RecipeIngredientSave(600m, Unit.Gram, 1, null, null, "For the sauce ...", "in cubes …", false)],
            Steps = [new RecipeStep("Cook the rice ...", 12, false)],
        };

        var errors = RecipeRules.CheckPublish(save);

        Assert.Contains(new RuleError("name", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("description", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("ingredients[0].section", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("ingredients[0].note", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("steps[0].text", RecipeRule.HasGap), errors);
    }

    [Fact]
    public void CheckPublish_GapInAVariation_ReportsTheVariationFields()
    {
        var variation = new RecipeVariationSave(
            "Vegetarian ...",
            [new RecipeVariationChangeSave(VariationChangeKind.Replace, 0, new RecipeIngredientSave(200m, Unit.Gram, 1, null, null, "Saus …", "extra ...", false))],
            [new RecipeVariationStep("Fry ...", null, false, 0, null)]);

        var errors = RecipeRules.CheckPublish(Valid() with { Variations = [variation] });

        Assert.Contains(new RuleError("variations[0].name", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("variations[0].steps[0].text", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("variations[0].changes[0].to.section", RecipeRule.HasGap), errors);
        Assert.Contains(new RuleError("variations[0].changes[0].to.note", RecipeRule.HasGap), errors);
    }
}
