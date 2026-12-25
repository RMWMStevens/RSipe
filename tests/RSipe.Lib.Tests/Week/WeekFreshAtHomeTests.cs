using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

/// <summary>The "Buy fresh" warning with the At home list: an ingredient there is enough of for the meal gets none (R17).</summary>
public sealed class WeekFreshAtHomeTests
{
    private static readonly IngredientName Salmon = new(8, "zalmfilet", null, "salmon fillet", null);

    private static readonly RecipeDetails Dish = new(1, "Salmon dish", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
        SourceKind.Own, null, null, null, false, false, null, 1,
        [new RecipeIngredientLine(500, Unit.Gram, Salmon, null, null, false)], [], [], []);

    private static AtHomeItem Packs(int count) => new(1, Salmon, null, count, new PackSize(250, Unit.Gram), false);

    [Theory]
    [InlineData(2, 4, true)]
    [InlineData(1, 4, false)]
    // Half the servings need half the salmon, so one pack is enough.
    [InlineData(1, 2, true)]
    public void CoveredAtHome_HoldsTheIngredientOnlyWhenThereIsEnoughForTheMeal(int packs, int servings, bool covered) =>
        Assert.Equal(covered, ShoppingSum.CoveredAtHome(Dish, servings, [Packs(packs)]).Contains(Salmon.Id));

    [Fact]
    public void CoveredAtHome_WithoutItOnTheList_IsEmpty() =>
        Assert.Empty(ShoppingSum.CoveredAtHome(Dish, 4, []));

    [Fact]
    public void ForMeal_LeavesOutWhatIsCoveredAtHome()
    {
        // Cooked Friday and bought Wednesday: both keep one day too short, only the mince is not at home.
        FreshLine[] lines = [new(Salmon.Id, "salmon", 1), new(9, "mince", 1)];
        var days = ShoppingDays.Wednesday | ShoppingDays.Saturday;

        var warnings = WeekFresh.ForMeal(Meal(1, 1, Monday.AddDays(4)), lines, days, Monday, Monday, new HashSet<int> { Salmon.Id });

        Assert.Equal([9], warnings.Select(warning => warning.IngredientId));
    }
}
