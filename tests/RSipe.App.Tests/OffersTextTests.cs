using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Globalization;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The offer words the recipe page shares through RecipeText: the deal of a line, and the lines the shown recipe has.
public sealed class OffersTextTests
{
    private static readonly IStringLocalizer<OffersStrings> English = new EnglishOffersWords();

    [Fact]
    public void DealText_ALoyaltyProgram_GoesBeforeTheMultiBuy()
    {
        var line = new RecipeOfferLine(1, "Jumbo", "Courgette", 1.50m, 2.50m, "Bonuskaart", 2, 3.00m, null);

        Assert.Equal("with Bonuskaart", RecipeText.DealText(English, line));
    }

    [Fact]
    public void DealText_AMultiBuy_NamesTheBundleAndItsPrice()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = AppCultures.English();
            var line = new RecipeOfferLine(1, "Jumbo", "Courgette", 1.50m, 2.50m, null, 2, 3.50m, null);

            Assert.Equal("2 for €3.50", RecipeText.DealText(English, line));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void DealText_NoDeal_IsNull()
    {
        var line = new RecipeOfferLine(1, "Jumbo", "Courgette", 1.50m, 2.50m, null, null, null, null);

        Assert.Null(RecipeText.DealText(English, line));
    }

    [Fact]
    public void ShownOffers_ALineTheShownRecipeLacks_IsLeftOut()
    {
        var recipe = new RecipeDetails(
            1, "Courgette pasta", null, RecipeTypes.Dinner, 2, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Mia", 1,
            [new RecipeIngredientLine(300m, Unit.Gram, new IngredientName(1, "courgette", "courgettes", "courgette", "courgettes"), null, null, false)],
            [], [], []);
        var offers = new RecipeOffersResponse(
            [
                new RecipeOfferLine(1, "Jumbo", "Courgette", 1.50m, 2.50m, null, null, null, null),
                new RecipeOfferLine(2, "Jumbo", "Ui", 0.50m, 1.00m, null, null, null, null),
            ],
            Fresh: true);

        var shown = RecipeText.ShownOffers(offers, recipe);

        var line = Assert.Single(shown);
        Assert.Equal(1, line.Offer.IngredientId);
        Assert.NotEqual("", line.Name);
    }

    private sealed class EnglishOffersWords : IStringLocalizer<OffersStrings>
    {
        private static readonly Dictionary<string, string> Texts = ResourceTexts.Read("OffersStrings.resx");

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
