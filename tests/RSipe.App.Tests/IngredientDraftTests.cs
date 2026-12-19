using RSipe.Client.Services;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class IngredientDraftTests
{
    [Theory]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("12,5", 12.5)]
    [InlineData("12.5", 12.5)]
    [InlineData("abc", 0.0)]
    public void ToSave_GramsPerPieceText_BecomesANumber_NoneOrZeroForUnreadableText(string typed, double? expected)
    {
        var draft = new IngredientDraft { GramsPerPiece = typed };

        // Unreadable text goes as 0 on purpose: the server refuses it with the rule for that field.
        Assert.Equal(expected is null ? null : (decimal)expected, draft.ToSave().GramsPerPiece);
    }

    [Fact]
    public void Allergens_AreTheTickedBoxes_NoneWhenNoneOfThese_AndUnknownWithNeither()
    {
        var ticked = new IngredientDraft { Ticked = Allergens.Gluten | Allergens.Milk };
        var none = new IngredientDraft { NoneOfThese = true };
        var unknown = new IngredientDraft();

        Assert.Equal(Allergens.Gluten | Allergens.Milk, ticked.ToSave().Allergens);
        Assert.Equal(Allergens.None, none.ToSave().Allergens);
        Assert.Null(unknown.ToSave().Allergens);
    }

    [Fact]
    public void Of_ThenToSave_GivesBackWhatWasStored()
    {
        var nevo = new NevoFoodInfo(1, "Aardappelen rauw", "Potatoes raw", 73);
        var stored = new AdminIngredient(
            7, "ui", "uien", "onion", "onions", DietLevel.Vegan, Allergens.None, true, null, 3, nevo, 110.5m);

        var save = IngredientDraft.Of(stored).ToSave();

        Assert.Equal(new IngredientAdminSave("ui", "uien", "onion", "onions", DietLevel.Vegan, Allergens.None, 1, 110.5m), save);
    }

    [Fact]
    public void Of_AnIngredientWithNoLabelsYet_HasNeitherABoxNorNoneOfThese()
    {
        var stored = new AdminIngredient(8, null, null, "salt", null, null, null, false, null, 0, null, null);

        var draft = IngredientDraft.Of(stored);

        Assert.Null(draft.Allergens);
        Assert.False(draft.NoneOfThese);
        Assert.Equal("", draft.GramsPerPiece);
    }
}
