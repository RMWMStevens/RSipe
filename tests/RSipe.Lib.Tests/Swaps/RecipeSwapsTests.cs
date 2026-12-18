using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;
using RSipe.Lib.Tests.Food;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Swaps;

public sealed class RecipeSwapsTests
{
    private static readonly IngredientName Egg = new(20, "ei", null, "egg", null, DietLevel.Vegetarian, Allergens.Eggs);
    private static readonly IngredientName Aquafaba = new(21, "aquafaba", null, "aquafaba", null, DietLevel.Vegan, Allergens.None);
    private static readonly IngredientName PlantButter = new(22, "plantaardige boter", null, "plant butter", null, DietLevel.Vegan, Allergens.None);
    private static readonly IngredientName Unlabelled = new(23, "nieuw", null, "new thing", null);
    private static readonly IngredientName SoyButter = new(24, "sojaboter", null, "soy butter", null, DietLevel.Vegan, Allergens.Milk);

    private static CatalogueSwap Swap(int id, IngredientName from, IngredientName to, decimal factor = 1, Unit? unit = null, string? tip = null) =>
        new(id, from, to, factor, unit, tip is null ? null : "nl " + tip, tip);

    private static readonly CatalogueSwap[] Swaps =
    [
        Swap(1, Butter, SoyButter, tip: "Melt it first."),
        Swap(2, Butter, PlantButter, tip: "Use it as butter."),
        Swap(3, Chicken, Mushroom, 2),
        Swap(4, Egg, Aquafaba, 45, Unit.Millilitre),
        Swap(5, Chicken, Unlabelled),
    ];

    private static RecipeDetails Recipe(string[] steps, params RecipeVariation[] variations) =>
        FoodKit.Recipe([Rice, Butter, Chicken], steps, variations);

    [Fact]
    public void Pick_TakesTheFirstSwapInOrderWhoseNewIngredientFits()
    {
        // Soy butter has milk, which this member avoids: the next swap fits.
        Assert.Equal(2, SwapPick.For(Rules(allergens: Allergens.Milk), Swaps, Butter)!.Id);
        Assert.Equal(1, SwapPick.For(Rules(diet: DietLevel.Vegan), Swaps, Butter)!.Id);
    }

    [Fact]
    public void Pick_AnIngredientWithNoLabels_NeverFits_ForARuleThatNeedsThem()
    {
        Assert.Null(SwapPick.For(Rules(diet: DietLevel.Vegan), [Swap(5, Chicken, Unlabelled)], Chicken));
    }

    [Fact]
    public void Pick_ANamedAvoid_IsNotPicked()
    {
        Assert.Equal(2, SwapPick.For(Rules(avoid: [SoyButter]), Swaps, Butter)!.Id);
    }

    [Fact]
    public void Pick_NoSwapForTheIngredient_GivesNull()
    {
        Assert.Null(SwapPick.For(Rules(diet: DietLevel.Vegan), Swaps, Rice));
    }

    [Fact]
    public void Swapped_MultipliesTheAmount_InTheSwapsUnitOrTheLines()
    {
        var piece = new RecipeIngredientLine(2, Unit.Piece, Egg, null, "large", false);

        var aquafaba = SwapPick.Swapped(piece, Swaps[3]);
        Assert.Equal((90m, Unit.Millilitre, "large"), (aquafaba.Amount, aquafaba.Unit, aquafaba.Note));
        Assert.Same(Aquafaba, aquafaba.Ingredient);

        var grams = SwapPick.Swapped(new RecipeIngredientLine(200, Unit.Gram, Chicken, "sauce", null, true), Swaps[2]);
        Assert.Equal((400m, Unit.Gram, "sauce", true), (grams.Amount, grams.Unit, grams.Section, grams.DontScale));
    }

    [Fact]
    public void Swapped_TakesTheShopSectionStapleFlagAndPackOfTheNewIngredient()
    {
        var butter = new RecipeIngredientLine(
            300, Unit.Gram, Butter, null, null, false, SupermarketSection.DairyEggs, true, new PackSize(250, Unit.Gram));
        var swap = Swap(9, Butter, PlantButter) with { ToSection = SupermarketSection.Other, ToIsStaple = false, ToPack = new PackSize(200, Unit.Gram) };

        var swapped = SwapPick.Swapped(butter, swap);

        Assert.Equal((SupermarketSection.Other, false, new PackSize(200, Unit.Gram)), (swapped.ShopSection, swapped.IsStaple, swapped.Pack));
    }

    [Fact]
    public void Swapped_ASwapThatKnowsNoShopValues_GivesTheLineNone()
    {
        var butter = new RecipeIngredientLine(
            300, Unit.Gram, Butter, null, null, false, SupermarketSection.DairyEggs, true, new PackSize(250, Unit.Gram));

        var swapped = SwapPick.Swapped(butter, Swaps[0]);

        Assert.Equal((null, false, null), (swapped.ShopSection, swapped.IsStaple, swapped.Pack));
    }

    [Fact]
    public void Swapped_ALineWithNoAmount_StaysWithout()
    {
        var pinch = new RecipeIngredientLine(null, Unit.None, Egg, null, null, false);

        Assert.Null(SwapPick.Swapped(pinch, Swaps[3]).Amount);
    }

    [Fact]
    public void Apply_SwapsTheAvoidedLines_AndMarksThem()
    {
        var applied = RecipeSwaps.Apply(Recipe(["Fry the chicken breast in the butter."]), 0, Rules(diet: DietLevel.Vegan), Swaps, "en");

        Assert.Equal([Rice, SoyButter, Mushroom], applied.Lines.Select(line => line.Line.Ingredient));
        Assert.Null(applied.VariationName);
        Assert.Equal([null, Butter, Chicken], applied.Lines.Select(line => line.Swap?.Was.Ingredient));
        Assert.Equal(2, applied.SwapsMade.Count);
        Assert.Equal("Melt it first.", applied.SwapsMade[0].Tip);
        Assert.Equal(FoodRuleStatus.Avoid, applied.SwapsMade[0].Why.Status);
        Assert.Equal(2m, applied.Lines[2].Line.Amount / applied.Lines[2].Swap!.Was.Amount);
        Assert.Equal("Fry the mushrooms in the soy butter.", applied.Steps[0].Step.Text);
    }

    [Fact]
    public void Apply_TheNutritionFollowsTheSwappedLines()
    {
        var butter = Butter with { Nutrition = new IngredientNutrition(700m, 0m, 0m, 80m, GramsPerPiece: 100m) };
        var soy = SoyButter with { Nutrition = new IngredientNutrition(500m, 0m, 0m, 55m, GramsPerPiece: 100m) };
        var recipe = FoodKit.Recipe([butter], ["Melt the butter."]);

        var applied = RecipeSwaps.Apply(recipe, 0, Rules(diet: DietLevel.Vegan), [Swap(1, butter, soy)], "en");

        Assert.Equal(700m, RecipeNutrition.Of(recipe.Ingredients, 1, YieldUnit.People).Kcal);
        Assert.Equal(500m, RecipeNutrition.Of(applied.PlainLines, 1, YieldUnit.People).Kcal);
    }

    [Fact]
    public void Apply_ALineWithNoFittingSwap_KeepsItsWarning()
    {
        var applied = RecipeSwaps.Apply(Recipe(["Cook."]), 0, Rules(diet: DietLevel.Vegan, avoid: [Rice]), Swaps, "en");

        Assert.Same(Rice, applied.Lines[0].Line.Ingredient);
        Assert.Null(applied.Lines[0].Swap);
        Assert.Equal(FoodRuleStatus.Avoid, FoodRuleReport.Of(Rules(diet: DietLevel.Vegan, avoid: [Rice]), applied.Lines).Check(0).Status);
    }

    [Fact]
    public void Apply_NothingToSwap_IsTheSameAsApplyingTheVariation()
    {
        var recipe = Recipe(["Cook."], Variation("Spicy", VariationCode.Spicy, [LeaveOut(1)]));

        var applied = RecipeSwaps.Apply(recipe, 1, Rules(allergens: Allergens.Gluten), Swaps, "en");

        var expected = RecipeVariations.Apply(recipe, 1, "en");
        Assert.Equal(expected.PlainLines, applied.PlainLines);
        Assert.Equal(expected.Steps.Select(step => step.Step), applied.Steps.Select(step => step.Step));
        Assert.Equal((expected.VariationName, expected.Code), (applied.VariationName, applied.Code));
        Assert.Empty(applied.SwapsMade);
        Assert.Equal(recipe.Ingredients, RecipeSwaps.Apply(recipe, 0, FoodRules.None, Swaps, "en").PlainLines);
    }

    [Fact]
    public void Apply_AVariationStaysFirst_AndSwapsFillWhatItLeavesAvoided()
    {
        // The author's Vegan variation swaps the butter but keeps the chicken.
        var recipe = Recipe(["Cook."], Variation("Vegan", VariationCode.Vegan, [Replace(1, Margarine)]));

        var applied = RecipeSwaps.Apply(recipe, 1, Rules(diet: DietLevel.Vegan), Swaps, "en");

        Assert.Equal("Vegan", applied.VariationName);
        Assert.Equal(VariationCode.Vegan, applied.Code);
        Assert.Equal([Rice, Margarine, Mushroom], applied.Lines.Select(line => line.Line.Ingredient));
        Assert.Equal([null, null, Chicken], applied.Lines.Select(line => line.Swap?.Was.Ingredient));
    }

    [Fact]
    public void Apply_ALineTheVariationReplacesWithAnAvoidedIngredient_IsSwappedInsideItsChange()
    {
        var recipe = Recipe(["Cook."], Variation("Other", VariationCode.Other, [Replace(0, Butter)]));

        var applied = RecipeSwaps.Apply(recipe, 1, Rules(allergens: Allergens.Milk), Swaps, "en");

        Assert.Equal([PlantButter, PlantButter], applied.Lines.Take(2).Select(line => line.Line.Ingredient));
        Assert.Equal(AppliedLineKind.Replaced, applied.Lines[0].Kind);
        Assert.Same(Rice, applied.Lines[0].InsteadOf);
        Assert.Same(Butter, applied.Lines[0].Swap!.Was.Ingredient);
    }

    [Fact]
    public void Apply_ALineTheVariationAdds_IsSwapped_AndALeftOutLineIsNot()
    {
        var recipe = Recipe(
            ["Cook."],
            Variation("Plus", VariationCode.Other, [LeaveOut(2), new RecipeVariationChange(VariationChangeKind.Add, null, Line(Butter))]));

        var applied = RecipeSwaps.Apply(recipe, 1, Rules(diet: DietLevel.Vegan), Swaps, "en");

        Assert.Equal([Rice, SoyButter, SoyButter], applied.Lines.Select(line => line.Line.Ingredient));
        Assert.Equal(AppliedLineKind.Added, applied.Lines[2].Kind);
        Assert.Single(applied.SwapsMade);
    }

    [Fact]
    public void Apply_TheSwapNamesTheNewIngredientInTheStep_LikeAVariationDoes()
    {
        var applied = RecipeSwaps.Apply(Recipe(["Melt the butter.", "Add the rice."]), 0, Rules(allergens: Allergens.Milk), Swaps, "en");

        Assert.Equal(["Melt the plant butter.", "Add the rice."], applied.Steps.Select(step => step.Step.Text));
        Assert.Single(applied.Steps[0].Swaps);
    }

    [Fact]
    public void Tips_ShowOnceUnderTheFirstStepThatNamesTheNewIngredient()
    {
        var applied = RecipeSwaps.Apply(Recipe(["Boil the rice.", "Melt the butter.", "Stir in more butter."]), 0, Rules(allergens: Allergens.Milk), Swaps, "en");

        var tips = SwapTips.Of(applied, [.. applied.Steps.Select(step => step.Step.Text)]);

        Assert.Equal([0, 1, 0], tips.Select(step => step.Count));
        Assert.Equal("Use it as butter.", tips[1][0].Tip);
    }

    [Fact]
    public void Tips_TwoIngredientsThatSwapToTheSameOne_ShowTheirTipsTogether_AndTheSameWordsOnce()
    {
        var recipe = FoodKit.Recipe([Butter, Chicken, Egg], ["Add the mushrooms."]);
        var swaps = new[] { Swap(1, Butter, Mushroom, tip: "Fry it."), Swap(2, Chicken, Mushroom, tip: "Fry it."), Swap(3, Egg, Mushroom, tip: "Slice it.") };

        var applied = RecipeSwaps.Apply(recipe, 0, Rules(diet: DietLevel.Vegan), swaps, "en");
        var tips = SwapTips.Of(applied, ["Add the mushrooms."]);

        Assert.Equal(["Fry it.", "Slice it."], tips[0].Select(swap => swap.Tip));
    }

    [Fact]
    public void Tips_ASwapWithNoTip_ShowsNothing()
    {
        var applied = RecipeSwaps.Apply(Recipe(["Fry the chicken."]), 0, Rules(diet: DietLevel.Vegan), [Swap(3, Chicken, Mushroom, 2)], "en");

        Assert.All(SwapTips.Of(applied, ["Fry the mushrooms."]), step => Assert.Empty(step));
    }

    [Fact]
    public void Tip_TakesTheAppLanguage_ElseTheOtherOne()
    {
        var swap = new CatalogueSwap(1, Butter, PlantButter, 1, null, "Dutch tip", null);

        Assert.Equal("Dutch tip", swap.Tip("en"));
        Assert.Equal("Dutch tip", swap.Tip("nl"));
        Assert.Null(Swap(2, Butter, PlantButter).Tip("en"));
    }

    [Fact]
    public void Make_Vegan_ReplacesEachBreakingLineWithASwap_AndNamesThoseWithNone()
    {
        var recipe = FoodKit.Recipe([Rice, Butter, Chicken, Pesto], ["Cook."]);
        var swaps = Swaps.Where(swap => swap.From.Id != Chicken.Id).ToArray();

        var made = MakeVariation.Build(recipe, VariationCode.Vegan, "Vegan", swaps, "en");

        Assert.Equal(("Vegan", VariationCode.Vegan), (made.Variation.Name, made.Variation.Code));
        Assert.Equal([1], made.Variation.Changes.Select(change => change.FromLine!.Value));
        Assert.Equal(SoyButter, made.Variation.Changes[0].To!.Ingredient);
        Assert.Equal("Melt it first.", made.Variation.Changes[0].To!.Note);
        Assert.Equal([Chicken], made.NoSwap);
    }

    [Fact]
    public void Make_TheLinesOwnNoteStays_WhenItHasOne()
    {
        var recipe = FoodKit.Recipe([Butter], ["Cook."]) with { Ingredients = [Line(Butter) with { Note = "soft" }] };

        var made = MakeVariation.Build(recipe, VariationCode.DairyFree, "Dairy free", Swaps, "en");

        Assert.Equal("soft", made.Variation.Changes[0].To!.Note);
        Assert.Equal(PlantButter, made.Variation.Changes[0].To!.Ingredient);
    }

    [Fact]
    public void Make_GlutenFree_AndDairyFree_UseTheirOwnRule()
    {
        var recipe = FoodKit.Recipe([Bread, Butter], ["Cook."]);

        Assert.Equal([0], MakeVariation.Build(recipe, VariationCode.GlutenFree, "Gluten free", [Swap(9, Bread, Rice)], "en").Variation.Changes.Select(change => change.FromLine!.Value));
        Assert.Equal([1], MakeVariation.Build(recipe, VariationCode.DairyFree, "Dairy free", Swaps, "en").Variation.Changes.Select(change => change.FromLine!.Value));
    }

    [Fact]
    public void Offered_OnlyWhenALabelBreaksTheCode_AndTheAuthorHasNoSuchVariation()
    {
        var plain = FoodKit.Recipe([Rice, Mushroom], ["Cook."]);
        var dairy = FoodKit.Recipe([Rice, Butter], ["Cook."]);
        var withVegan = FoodKit.Recipe([Rice, Butter], ["Cook."], Variation("Vegan", VariationCode.Vegan, [Replace(1, Margarine)]));

        Assert.All(MakeVariation.Codes, code => Assert.False(MakeVariation.Offered(plain, code)));
        Assert.True(MakeVariation.Offered(dairy, VariationCode.Vegan));
        Assert.True(MakeVariation.Offered(dairy, VariationCode.DairyFree));
        Assert.False(MakeVariation.Offered(dairy, VariationCode.GlutenFree));
        Assert.False(MakeVariation.Offered(withVegan, VariationCode.Vegan));
        Assert.True(MakeVariation.Offered(withVegan, VariationCode.DairyFree));
    }

    [Fact]
    public void OfferedToReaders_ACodeOfAContributedVariation_HidesTheOption_AsTheAuthorsDoes()
    {
        var dairy = FoodKit.Recipe([Rice, Butter], ["Cook."]);
        var contributed = new ContributedVariation(7, "Bo", false, false, false, Variation("Vegan", VariationCode.Vegan, [Replace(1, Margarine)]), []);
        var withContributed = dairy with { ContributedVariations = [contributed] };
        var withAuthors = FoodKit.Recipe([Rice, Butter], ["Cook."], Variation("Vegan", VariationCode.Vegan, [Replace(1, Margarine)]));

        Assert.True(MakeVariation.OfferedToReaders(dairy, VariationCode.Vegan));
        Assert.False(MakeVariation.OfferedToReaders(withContributed, VariationCode.Vegan));
        Assert.False(MakeVariation.OfferedToReaders(withAuthors, VariationCode.Vegan));
        Assert.True(MakeVariation.OfferedToReaders(withContributed, VariationCode.DairyFree));

        // The pages that fill in a variation keep their own rule: a contributed variation does not stop them.
        Assert.True(MakeVariation.Offered(withContributed, VariationCode.Vegan));
    }

    [Theory]
    [InlineData(DietLevel.Vegan, new VariationCode[0])]
    [InlineData(DietLevel.Vegetarian, new[] { VariationCode.Vegan, VariationCode.Vegetarian })]
    [InlineData(DietLevel.Fish, new[] { VariationCode.Vegan, VariationCode.Vegetarian })]
    [InlineData(DietLevel.Meat, new[] { VariationCode.Vegan, VariationCode.Vegetarian })]
    public void ForDiet_OnlyADietAboveVegan_HasCodes(DietLevel diet, VariationCode[] expected)
    {
        Assert.Equal(expected, MakeVariation.ForDiet(diet));
    }

    [Fact]
    public void ForAllergen_OnlyMilkAndGluten_HaveACode()
    {
        Assert.Equal([VariationCode.DairyFree], MakeVariation.ForAllergen(Allergens.Milk));
        Assert.Equal([VariationCode.GlutenFree], MakeVariation.ForAllergen(Allergens.Gluten));
        Assert.All(Enum.GetValues<Allergens>().Where(allergen => allergen is not (Allergens.Milk or Allergens.Gluten or Allergens.None)), allergen => Assert.Empty(MakeVariation.ForAllergen(allergen)));
    }

    // The pills and the options read the same labels: a code the recipe offers always has a pill that names a code of it.
    [Fact]
    public void ForDietAndForAllergen_EveryOfferedCode_HasAPillThatLeadsToIt()
    {
        var recipe = FoodKit.Recipe([Rice, Butter, Chicken], ["Cook."]);
        var labels = RecipeLabels.Of(recipe.Ingredients.Select(line => line.Ingredient));
        var pillCodes = FoodRulesRules.SingleAllergens.Where(flag => labels.Allergens.HasFlag(flag)).SelectMany(MakeVariation.ForAllergen)
            .Concat(MakeVariation.ForDiet(labels.Diet!.Value)).ToList();

        Assert.All(MakeVariation.Codes.Where(code => MakeVariation.OfferedToReaders(recipe, code)), code => Assert.Contains(code, pillCodes));
    }

    [Fact]
    public void Offered_AnIngredientWithNoLabels_BreaksNothing()
    {
        Assert.False(MakeVariation.Offered(FoodKit.Recipe([Pesto], ["Cook."]), VariationCode.Vegan));
    }

    [Theory]
    [InlineData(1, 0, null, null, null)]
    [InlineData(0.005, 0, null, null, SwapProblem.Factor)]
    [InlineData(100.5, 0, null, null, SwapProblem.Factor)]
    [InlineData(1, 99, null, null, SwapProblem.Unit)]
    public void Rules_CheckTheFactorAndTheUnit(double factor, int unit, string? nl, string? en, SwapProblem? expected)
    {
        Unit? asUnit = unit == 0 ? null : (Unit)unit;

        Assert.Equal(expected, SwapRules.Check(new SwapChange((decimal)factor, asUnit, nl, en)));
    }

    [Fact]
    public void Rules_ATipOver200Characters_AndAPairWithItself_AreRefused()
    {
        Assert.Equal(SwapProblem.TipTooLong, SwapRules.Check(new SwapChange(1, null, new string('a', 201), null)));
        Assert.Null(SwapRules.Check(new SwapChange(1, null, new string('a', 200), "  ")));
        Assert.Equal(SwapProblem.SameIngredient, SwapRules.Check(new SwapSave(3, 3, 1, null, null, null)));
        Assert.Null(SwapRules.Stored("  "));
        Assert.Equal("x", SwapRules.Stored(" x "));
    }

    [Fact]
    public void Rules_ATipWithContactDetails_IsRefused_AndInvisibleCharactersAreTakenOut()
    {
        var change = new SwapChange(1, null, "Zacht is lekker.", "See bit.ly/abc");

        Assert.Equal(SwapProblem.ContactInTip, SwapRules.Check(change));
        Assert.Equal(new RuleError("tipEn", RecipeRule.LinkInText, "bit.ly/abc"), SwapRules.FindContactInTips(change));
        Assert.Equal("Zacht", SwapRules.Stored("Za" + (char)0x200B + "cht"));
    }
}
