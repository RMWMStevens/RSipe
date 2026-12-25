using RSipe.Client.Services;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Tests;

/// <summary>The guest rules of the recipes the member opened with them, in memory.</summary>
public sealed class GuestRulesStoreTests
{
    private const string Filters = GuestRulesStore.FiltersMarker;

    private static readonly GuestRules Both = new(DietLevel.Vegan, Allergens.Milk, []);

    [Fact]
    public void ARecipeOpenedWithoutTheMarker_GetsNoRules()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(3, Both);

        Assert.Null(store.RulesOf(3, null));
        Assert.Null(store.RulesOf(3, GuestRulesStore.MealMarker(7)));
        Assert.Null(store.RulesOf(4, Filters));
    }

    [Fact]
    public void Stop_RemovesOnlyThatRuleOfThatRecipe_UntilTheNextOpen_AndForgetClears()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(3, Both);
        store.OpenFromFilters(4, Both);

        store.Stop(3, new GuestRules(null, Allergens.Milk, []));

        var stopped = store.RulesOf(3, Filters)!;
        Assert.Equal((DietLevel.Vegan, Allergens.None), (stopped.Diet, stopped.Allergens));
        Assert.Equal(Allergens.Milk, store.RulesOf(4, Filters)!.Allergens);

        store.OpenFromFilters(3, Both);
        Assert.Equal(Allergens.Milk, store.RulesOf(3, Filters)!.Allergens);

        store.Forget();
        Assert.Null(store.RulesOf(3, Filters));
        Assert.Null(store.RulesOf(4, Filters));
    }
}
