using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The "Make it" options of the recipe page: who is offered which, and where each option goes (docs/features/swaps.md).</summary>
public sealed class MakeItOfferTests
{
    // Butter is vegetarian and has milk: it breaks vegan and dairy free, not vegetarian.
    private static readonly IngredientName Butter = new(2, "boter", null, "butter", null, DietLevel.Vegetarian, Allergens.Milk);

    private static RecipeDetails WithButter(bool mine, bool draft = false, IReadOnlyList<RecipeVariation>? variations = null) =>
        RecipeKit.Details(5) with
        {
            IsMine = mine,
            IsDraft = draft,
            Ingredients = [new RecipeIngredientLine(1, Unit.None, Butter, null, null, false)],
            Variations = variations ?? [],
        };

    [Fact]
    public void Codes_TheAuthorWithTheMostVariations_GetsNone()
    {
        var variations = Enumerable.Range(1, RecipeRules.VariationsMax).Select(number => new RecipeVariation($"Variation {number}", [], [])).ToList();

        Assert.Empty(new MakeItOffer(WithButter(mine: true, variations: variations), from: null).Codes);
        Assert.NotEmpty(new MakeItOffer(WithButter(mine: true, variations: variations[1..]), from: null).Codes);
    }

    [Fact]
    public void Codes_ReaderOfADraft_GetsNone()
    {
        Assert.Empty(new MakeItOffer(WithButter(mine: false, draft: true), from: null).Codes);
    }

    [Fact]
    public void Codes_ReaderOfAPublishedRecipe_GetsTheCodesTheLabelsBreak_AndThePillsLeadToThem()
    {
        var offer = new MakeItOffer(WithButter(mine: false), from: null);

        Assert.Equal([VariationCode.Vegan, VariationCode.DairyFree], offer.Codes);
        Assert.Equal([VariationCode.Vegan], offer.ForDiet(DietLevel.Vegetarian));
        Assert.Equal([VariationCode.DairyFree], offer.ForAllergen(Allergens.Milk));
        Assert.Empty(offer.ForAllergen(Allergens.Gluten));
    }

    // One that needs an update is also sent to its maker and the admin, whose new variation could not take its name.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void Codes_AContributedVariationWithTheCode_TakesTheOption_ButNotTheAuthorsOnceItNeedsAnUpdate(bool mine, bool needsUpdate, bool offered)
    {
        var vegan = new ContributedVariation(1, "Ben", false, false, needsUpdate, new RecipeVariation("Vegan", [], [], VariationCode.Vegan), []);

        var offer = new MakeItOffer(WithButter(mine) with { ContributedVariations = [vegan] }, from: null);

        Assert.Equal(offered, offer.Codes.Contains(VariationCode.Vegan));
    }

    [Theory]
    [InlineData(true, null, "recipes/5/edit/ingredients?make=vegan")]
    [InlineData(true, "find", "recipes/5/edit/ingredients?make=vegan&from=find")]
    [InlineData(true, "offers", "recipes/5/edit/ingredients?make=vegan&from=offers")]
    [InlineData(false, null, "recipes/5/variations/new?make=vegan")]
    [InlineData(false, "find", "recipes/5/variations/new?make=vegan&from=find")]
    public void Address_AuthorGoesToTheEditor_ReaderToTheNewVariationPage(bool mine, string? from, string expected)
    {
        Assert.Equal(expected, new MakeItOffer(WithButter(mine), from).Address(VariationCode.Vegan));
    }
}
