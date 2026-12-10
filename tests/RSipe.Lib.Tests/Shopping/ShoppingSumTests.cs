using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using static RSipe.Lib.Tests.Shopping.ShoppingKit;

namespace RSipe.Lib.Tests.Shopping;

public sealed class ShoppingSumTests
{
    [Fact]
    public void Of_SameIngredientInTwoRecipes_AddsTheAmounts()
    {
        var result = Sum([
            Recipe(1, "Pasta", 4, 4, Line(Chicken, 200, Unit.Gram, SupermarketSection.MeatFishVegetarian)),
            Recipe(2, "Chili", 4, 4, Line(Chicken, 300, Unit.Gram, SupermarketSection.MeatFishVegetarian))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(500, Unit.Gram)], line.Amounts);
        Assert.Equal("500 g chicken breast", LineOf(line));
    }

    [Fact]
    public void Of_SameIngredientTwiceInOneRecipe_AddsTheAmountsAndKeepsOnePart()
    {
        var result = Sum([Recipe(1, "Pasta", 4, 4, Line(Onion, 1, Unit.Piece), Line(Onion, 2, Unit.Piece))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(3, Unit.Piece)], line.Amounts);
        var part = Assert.Single(line.Parts);
        Assert.Equal([new ShoppingAmount(3, Unit.Piece)], part.Amounts);
    }

    [Fact]
    public void Of_GramsAndKilograms_AddUpAndShowAsKilogramsFrom1000Grams()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Chicken, 500, Unit.Gram)),
            Recipe(2, "B", 4, 4, Line(Chicken, 1, Unit.Kilogram))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(1500, Unit.Gram)], line.Amounts);
        Assert.Equal("1.5 kg chicken breast", LineOf(line));
    }

    [Fact]
    public void Of_MillilitresAndLitres_AddUpAndShowAsLitresFrom1000Millilitres()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Milk, 250, Unit.Millilitre)),
            Recipe(2, "B", 4, 4, Line(Milk, 1, Unit.Litre))]);

        Assert.Equal("1.25 l milk", LineOf(Assert.Single(result.Lines)));
    }

    [Fact]
    public void Of_PiecesAndNoUnit_AddUpAsOneCount()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Onion, 1, Unit.Piece)),
            Recipe(2, "B", 4, 4, Line(Onion, 2, Unit.None))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(3, Unit.Piece)], line.Amounts);
        Assert.Equal("3 onions", LineOf(line));
    }

    [Fact]
    public void Of_UnitsThatDoNotAddUp_StayOnOneLineJoinedByPlus()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Onion, 1, Unit.Piece)),
            Recipe(2, "B", 4, 4, Line(Onion, 100, Unit.Gram))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal("1 onion + 100 g", LineOf(line));
    }

    [Fact]
    public void Of_TheCountComesFirstWhateverTheOrderOfTheRecipes()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Onion, 100, Unit.Gram), Line(Onion, 2, Unit.Teaspoon)),
            Recipe(2, "B", 4, 4, Line(Onion, 3, Unit.Piece))]);

        Assert.Equal("3 onions + 100 g + 2 tsp", LineOf(Assert.Single(result.Lines)));
    }

    [Fact]
    public void Of_Spoons_AddUpOnlyWithTheirOwnKind()
    {
        var result = Sum([Recipe(1, "A", 4, 4,
            Line(Salt, 1, Unit.Tablespoon), Line(Salt, 1, Unit.Teaspoon), Line(Salt, 2, Unit.Tablespoon))]);

        Assert.Equal([new ShoppingAmount(3, Unit.Tablespoon), new ShoppingAmount(1, Unit.Teaspoon)], Assert.Single(result.Lines).Amounts);
    }

    [Fact]
    public void Of_LinesWithoutAmount_AddNoAmountAndAnIngredientWithOnlySuchLinesShowsItsNameAlone()
    {
        var result = Sum([Recipe(1, "A", 4, 4,
            Line(Onion, null, Unit.None), Line(Mystery, null, Unit.None), Line(Onion, 2, Unit.Piece))]);

        Assert.Equal("2 onions", LineOf(result.Lines.Single(line => line.Ingredient == Onion)));
        var mystery = result.Lines.Single(line => line.Ingredient == Mystery);
        Assert.Empty(mystery.Amounts);
        Assert.Equal("seaweed", LineOf(mystery));
    }

    [Fact]
    public void Of_ScalesEachLineToThePickedServingsWithTheRecipesRounding()
    {
        // 150 g for 4 people is 225 g for 6 (Scaling), and 2 onions for 4 are 3 for 6.
        var result = Sum([Recipe(1, "A", 4, 6, Line(Chicken, 150, Unit.Gram), Line(Onion, 2, Unit.Piece))]);

        Assert.Equal("225 g chicken breast", LineOf(result.Lines.Single(line => line.Ingredient == Chicken)));
        Assert.Equal("3 onions", LineOf(result.Lines.Single(line => line.Ingredient == Onion)));
    }

    [Fact]
    public void Of_ALineThatDoesNotScaleKeepsItsWrittenAmount()
    {
        var result = Sum([Recipe(1, "A", 4, 12, Line(Salt, 1, Unit.Pinch, staple: false, dontScale: true), Line(Onion, 1, Unit.Piece))]);

        Assert.Equal("1 pinch salt", LineOf(result.Lines.Single(line => line.Ingredient == Salt)));
        Assert.Equal("3 onions", LineOf(result.Lines.Single(line => line.Ingredient == Onion)));
    }

    [Fact]
    public void Of_KeepsWhatEachRecipeNeedsWithItsServings()
    {
        var result = Sum([
            Recipe(1, "Pasta carbonara", 4, 4, Line(Onion, 1, Unit.Piece)),
            Recipe(2, "Chili sin carne", 4, 6, Line(Onion, 2, Unit.Piece), Line(Onion, 50, Unit.Gram), Line(Onion, 50, Unit.Gram))]);

        var line = Assert.Single(result.Lines);
        Assert.Collection(line.Parts,
            part =>
            {
                Assert.Equal((1, "Pasta carbonara", 4), (part.RecipeId, part.RecipeName, part.Servings));
                Assert.Equal([new ShoppingAmount(1, Unit.Piece)], part.Amounts);
            },
            part =>
            {
                Assert.Equal((2, "Chili sin carne", 6), (part.RecipeId, part.RecipeName, part.Servings));
                // 2 for 4 people is 3 for 6; the two 50 g lines are 75 g each, and 150 g together.
                Assert.Equal([new ShoppingAmount(3, Unit.Piece), new ShoppingAmount(150, Unit.Gram)], part.Amounts);
            });
        Assert.Equal("4 onions + 150 g", LineOf(line));
    }

    [Fact]
    public void Of_ARecipeWithoutAnAmountOfAnIngredientStillHasAPart()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Onion, null, Unit.None)),
            Recipe(2, "B", 4, 4, Line(Onion, 2, Unit.Piece))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal(2, line.Parts.Count);
        Assert.Empty(line.Parts[0].Amounts);
    }

    [Fact]
    public void Of_AStapleIsNotALineUntilItIsMoved()
    {
        var recipes = new[]
        {
            Recipe(1, "A", 4, 4, Line(Onion, 1, Unit.Piece), Line(Salt, 1, Unit.Teaspoon, SupermarketSection.SoupsSaucesHerbsOil, staple: true)),
            Recipe(2, "B", 4, 4, Line(Salt, 1, Unit.Teaspoon, SupermarketSection.SoupsSaucesHerbsOil, staple: true)),
        };

        var before = Sum(recipes);
        Assert.Equal([Onion], before.Lines.Select(line => line.Ingredient));
        var staple = Assert.Single(before.Staples);
        Assert.Equal(Salt, staple.Ingredient);

        var after = Sum(recipes, Salt.Id);
        Assert.Equal([Onion, Salt], after.Lines.Select(line => line.Ingredient));
        Assert.Empty(after.Staples);
        Assert.Equal("2 tsp salt", LineOf(after.Lines[1]));
    }

    [Fact]
    public void Of_AMovedStapleNoRecipeNeedsIsIgnored()
    {
        var result = Sum([Recipe(1, "A", 4, 4, Line(Onion, 1, Unit.Piece))], Salt.Id);

        Assert.Equal([Onion], result.Lines.Select(line => line.Ingredient));
    }

    [Fact]
    public void Of_SortsBySectionInTheDefaultOrderThenByNameAndPutsNoSectionLast()
    {
        var result = Sum([Recipe(1, "A", 4, 4,
            Line(Milk, 1, Unit.Litre, SupermarketSection.DairyEggs),
            Line(Mystery, 1, Unit.Piece, section: null),
            Line(Onion, 1, Unit.Piece, SupermarketSection.VegetablesFruit),
            Line(Chicken, 1, Unit.Piece, SupermarketSection.MeatFishVegetarian),
            Line(Banana, 1, Unit.Piece, SupermarketSection.VegetablesFruit),
            Line(Apple, 1, Unit.Piece, SupermarketSection.VegetablesFruit))]);

        Assert.Equal(
            ["apple", "banana", "onion", "chicken breast", "milk", "seaweed"],
            result.Lines.Select(line => line.Ingredient.NameEn));
        Assert.Equal(SupermarketSection.Other, result.Lines[^1].Section);
    }

    [Fact]
    public void Of_SortsByTheNameInTheAppsLanguage()
    {
        // In Dutch the onion is "ui" and the apple "appel": the order follows the Dutch names.
        var recipes = new[] { Recipe(1, "A", 4, 4, Line(Onion, 1, Unit.Piece), Line(Apple, 1, Unit.Piece), Line(Banana, 1, Unit.Piece)) };

        var english = ShoppingSum.Of(recipes, new HashSet<int>(), "en").Lines.Select(line => line.Ingredient.NameEn);
        var dutch = ShoppingSum.Of(recipes, new HashSet<int>(), "nl").Lines.Select(line => line.Ingredient.NameNl);

        Assert.Equal(["apple", "banana", "onion"], english);
        Assert.Equal(["appel", "banaan", "ui"], dutch);
    }

    [Fact]
    public void Of_TheStaplesBelowAreInAlphabeticalOrder()
    {
        var oil = new IngredientName(8, "olijfolie", null, "olive oil", null);
        var result = Sum([Recipe(1, "A", 4, 4,
            Line(Salt, 1, Unit.Pinch, staple: true), Line(oil, 1, Unit.Tablespoon, staple: true), Line(Onion, 1, Unit.Piece))]);

        Assert.Equal(["olive oil", "salt"], result.Staples.Select(line => line.Ingredient.NameEn));
    }

    [Fact]
    public void Of_NoRecipes_GivesNothing()
    {
        var result = Sum([]);

        Assert.Empty(result.Lines);
        Assert.Empty(result.Staples);
    }
}
