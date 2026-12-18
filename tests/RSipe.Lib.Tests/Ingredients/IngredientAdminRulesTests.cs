using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Ingredients;

public sealed class IngredientAdminRulesTests
{
    private static IngredientAdminSave Save(string? nameNl = null, string? nameEn = "Tomato", string? pluralEn = null, DietLevel? diet = DietLevel.Vegan, Allergens? allergens = Allergens.None) =>
        new(nameNl, null, nameEn, pluralEn, diet, allergens);

    [Fact]
    public void Check_AValidSave_BreaksNothing()
    {
        Assert.Empty(IngredientAdminRules.Check(Save(pluralEn: "Tomatoes"), labelsRequired: true));
    }

    [Fact]
    public void Check_NoName_NeedsOne()
    {
        var errors = IngredientAdminRules.Check(Save(nameEn: "  "), labelsRequired: true);

        Assert.Equal([new RuleError("name", RecipeRule.Required)], errors);
    }

    [Fact]
    public void Check_APluralWithoutItsName_NeedsTheName()
    {
        var errors = IngredientAdminRules.Check(new IngredientAdminSave(null, "tomaten", "Tomato", null, DietLevel.Vegan, Allergens.None), labelsRequired: true);

        Assert.Equal([new RuleError("nameNl", RecipeRule.Required)], errors);
    }

    [Fact]
    public void Check_ATooLongName_AndAControlCharacter_AreRefused()
    {
        Assert.Equal([new RuleError("nameEn", RecipeRule.TooLong)], IngredientAdminRules.Check(Save(nameEn: new string('a', RecipeRules.IngredientNameMax + 1)), labelsRequired: true));
        Assert.Equal([new RuleError("nameEn", RecipeRule.ControlCharacters)], IngredientAdminRules.Check(Save(nameEn: "to\u0007mato"), labelsRequired: true));
    }

    [Fact]
    public void Check_LabelsRequired_NeedsBoth()
    {
        var errors = IngredientAdminRules.Check(Save(diet: null, allergens: null), labelsRequired: true);

        Assert.Equal([new RuleError("diet", RecipeRule.Required), new RuleError("allergens", RecipeRule.Required)], errors);
    }

    [Fact]
    public void Check_LabelsNotRequired_AllowsNoneButNotOne()
    {
        Assert.Empty(IngredientAdminRules.Check(Save(diet: null, allergens: null), labelsRequired: false));
        Assert.Equal([new RuleError("allergens", RecipeRule.Required)], IngredientAdminRules.Check(Save(allergens: null), labelsRequired: false));
        Assert.Equal([new RuleError("diet", RecipeRule.Required)], IngredientAdminRules.Check(Save(diet: null), labelsRequired: false));
    }

    [Fact]
    public void Check_AnUnknownAllergenBit_IsRefused()
    {
        var errors = IngredientAdminRules.Check(Save(allergens: (Allergens)(1 << 20)), labelsRequired: true);

        Assert.Equal([new RuleError("allergens", RecipeRule.UnknownValue)], errors);
    }
}
