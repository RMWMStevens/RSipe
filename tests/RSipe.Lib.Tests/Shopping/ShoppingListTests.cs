using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

public sealed class ShoppingListTests
{
    [Fact]
    public void Rename_ToAnIdOnTheList_KeepsThatPickAlone()
    {
        var list = new ShoppingList([new ShoppingPick(-1, 4), new ShoppingPick(41, 2)], []);

        Assert.True(list.Rename(-1, 41));

        Assert.Equal([new ShoppingPick(41, 2)], list.Picks);
    }

    [Fact]
    public void Set_NewRecipe_IsAddedAtTheEnd()
    {
        var list = new ShoppingList();

        Assert.Equal(ShoppingSet.Added, list.Set(3, 4));
        Assert.Equal(ShoppingSet.Added, list.Set(5, 2));

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(5, 2)], list.Picks);
    }

    [Fact]
    public void Set_RecipeOnTheList_TakesTheNewServingsAndKeepsItsPlace()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4), new ShoppingPick(5, 2)], []);

        Assert.Equal(ShoppingSet.Changed, list.Set(3, 6));

        Assert.Equal([new ShoppingPick(3, 6), new ShoppingPick(5, 2)], list.Picks);
    }

    [Fact]
    public void Set_APick_ReplacesTheVariationAndSwapsStateOfARecipeOnTheList()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4, 1, "Vegan"), new ShoppingPick(5, 2)], []);

        Assert.Equal(ShoppingSet.Changed, list.Set(new ShoppingPick(3, 4, 2, "Quick")));
        Assert.Equal(ShoppingSet.Changed, list.Set(new ShoppingPick(3, 4, 2, "Quick", true)));
        Assert.Equal(ShoppingSet.Same, list.Set(new ShoppingPick(3, 4, 2, "Quick", true)));
        Assert.Equal(ShoppingSet.Changed, list.Set(new ShoppingPick(3, 4)));

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(5, 2)], list.Picks);
    }

    [Fact]
    public void Set_APickOfANewRecipe_IsAddedAtTheEnd_AndOnlyOnceWhateverItsVariation()
    {
        var list = new ShoppingList([new ShoppingPick(5, 2)], []);

        Assert.Equal(ShoppingSet.Added, list.Set(new ShoppingPick(3, 4, 1, "Vegan")));
        Assert.Equal(ShoppingSet.Changed, list.Set(new ShoppingPick(3, 2, RecipeVariations.Original)));

        Assert.Equal([new ShoppingPick(5, 2), new ShoppingPick(3, 2, RecipeVariations.Original)], list.Picks);
    }

    [Fact]
    public void ShoppingDay_NewServingsKeepIt_UndoPutsItBack_AndTheRecipePagesPickDropsIt()
    {
        var day = new DateOnly(2026, 12, 14);
        var list = new ShoppingList();
        list.Set(3, 4, day);

        list.Set(3, 6);
        Assert.Equal(day, Assert.Single(list.Picks).ShoppingDay);

        var removed = list.Remove(3)!;
        list.Restore(removed);
        Assert.Equal(day, Assert.Single(list.Picks).ShoppingDay);

        // The recipe page's Add makes a pick of what it shows, which has no day.
        Assert.Equal(ShoppingSet.Changed, list.Set(new ShoppingPick(3, 6)));
        Assert.Null(Assert.Single(list.Picks).ShoppingDay);
    }

    // The recipe page says "Already on your shopping list" for such a pick.
    [Fact]
    public void ReadsAs_LooksPastTheShoppingDayOnly()
    {
        var kept = new ShoppingPick(3, 4, ShoppingDay: new DateOnly(2026, 12, 14));

        Assert.True(new ShoppingPick(3, 4).ReadsAs(kept));
        Assert.False(new ShoppingPick(3, 6).ReadsAs(kept));
        Assert.False(new ShoppingPick(3, 4, SwapsOff: true).ReadsAs(kept));
    }

    [Fact]
    public void Set_NewServings_KeepTheVariationAndSwapsStateOfTheRecipe()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4, 1, "Vegan", true)], []);

        Assert.Equal(ShoppingSet.Changed, list.Set(3, 6));
        Assert.Equal(ShoppingSet.Same, list.Set(3, 6));

        Assert.Equal([new ShoppingPick(3, 6, 1, "Vegan", true)], list.Picks);
    }

    [Fact]
    public void Set_APickWithAVariationOutOfRange_Throws_AndAStoredOneIsLeftOut()
    {
        var tooHigh = new ShoppingPick(3, 4, RecipeRules.VariationsMax + 1);
        var tooLong = new ShoppingPick(4, 4, 1, new string('x', RecipeRules.VariationNameMax + 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ShoppingList().Set(tooHigh));
        Assert.Equal([5], new ShoppingList([tooHigh, tooLong, new ShoppingPick(5, 4, -3)], []).Picks.Select(pick => pick.RecipeId));
    }

    [Fact]
    public void Set_HalfABatch_IsKept()
    {
        var list = new ShoppingList();

        Assert.Equal(ShoppingSet.Added, list.Set(3, 12.5m));
        Assert.Equal(ShoppingSet.Changed, list.Set(3, 25m));
        Assert.Equal(ShoppingSet.Changed, list.Set(3, 0.5m));
        Assert.Equal(0.5m, list.Picks.Single().Servings);
    }

    [Fact]
    public void Set_TheSameServingsAgain_ChangesNothing()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4)], []);

        Assert.Equal(ShoppingSet.Same, list.Set(3, 4));
        Assert.Single(list.Picks);
    }

    [Fact]
    public void Set_PastTheLimit_IsFullAndChangesNothing()
    {
        var list = new ShoppingList([.. Enumerable.Range(1, ShoppingList.Max).Select(id => new ShoppingPick(id, 4))], []);

        Assert.Equal(ShoppingSet.Full, list.Set(99, 4));

        Assert.Equal(ShoppingList.Max, list.Picks.Count);
        Assert.DoesNotContain(list.Picks, pick => pick.RecipeId == 99);
        // A recipe on the list can still change when the list is full.
        Assert.Equal(ShoppingSet.Changed, list.Set(1, 5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.4)]
    [InlineData(1001)]
    public void Set_ServingsNotStorable_Throw(double servings)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShoppingList().Set(3, (decimal)servings));
    }

    [Fact]
    public void Remove_TakesTheRecipeOff()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4), new ShoppingPick(5, 2)], [7]);

        list.Remove(3);

        Assert.Equal([new ShoppingPick(5, 2)], list.Picks);
        Assert.Equal([7], list.MovedStaples);
    }

    [Fact]
    public void Remove_TheLastRecipe_TakesTheMovedStaplesWithIt()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4)], [7]);

        list.Remove(3);

        Assert.Empty(list.Picks);
        Assert.Empty(list.MovedStaples);
    }

    [Fact]
    public void Restore_PutsTheRecipeBackInItsOldPlace_AsItWas()
    {
        var pick = new ShoppingPick(5, 2, 1, "Vegan", true);
        var list = new ShoppingList([new ShoppingPick(3, 4), pick, new ShoppingPick(7, 6)], []);
        var removed = list.Remove(5);

        Assert.Equal(ShoppingSet.Added, list.Restore(removed!));

        Assert.Equal([new ShoppingPick(3, 4), pick, new ShoppingPick(7, 6)], list.Picks);
    }

    [Fact]
    public void Restore_TheLastRecipe_AlsoPutsTheMovedStaplesBack()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4)], [7]);
        var removed = list.Remove(3);

        list.Restore(removed!);

        Assert.Equal([new ShoppingPick(3, 4)], list.Picks);
        Assert.Equal([7], list.MovedStaples);
    }

    [Fact]
    public void Restore_ARecipeAddedAgainMeanwhile_LeavesIt()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4)], []);
        var removed = list.Remove(3);
        list.Set(3, 8);

        Assert.Equal(ShoppingSet.Same, list.Restore(removed!));

        Assert.Equal([new ShoppingPick(3, 8)], list.Picks);
    }

    [Fact]
    public void Restore_OnAListThatFilledUpMeanwhile_IsRefused()
    {
        var list = new ShoppingList([new ShoppingPick(999, 4)], []);
        var removed = list.Remove(999);
        for (var id = 1; id <= ShoppingList.Max; id++)
        {
            list.Set(id, 4);
        }

        Assert.Equal(ShoppingSet.Full, list.Restore(removed!));

        Assert.Equal(ShoppingList.Max, list.Picks.Count);
    }

    [Fact]
    public void Remove_ARecipeThatIsNotOnTheList_GivesNothing()
    {
        Assert.Null(new ShoppingList([new ShoppingPick(3, 4)], []).Remove(9));
    }

    [Fact]
    public void MoveStaple_Twice_IsKeptOnceAndClearResetsIt()
    {
        var list = new ShoppingList([new ShoppingPick(3, 4)], []);

        list.MoveStaple(7);
        list.MoveStaple(7);
        Assert.Equal([7], list.MovedStaples);

        list.Clear();
        Assert.Empty(list.Picks);
        Assert.Empty(list.MovedStaples);
    }

    [Fact]
    public void New_PicksAndStaplesTheRulesForbid_AreLeftOut()
    {
        var picks = new[]
        {
            new ShoppingPick(3, 4),
            new ShoppingPick(3, 8),
            new ShoppingPick(0, 4),
            new ShoppingPick(4, 0),
            new ShoppingPick(5, 2),
        };

        var list = new ShoppingList(picks, [7, 0, -2]);

        Assert.Equal([new ShoppingPick(3, 4), new ShoppingPick(5, 2)], list.Picks);
        Assert.Equal([7], list.MovedStaples);
    }

    [Fact]
    public void New_StaplesWithoutRecipes_AreForgotten()
    {
        Assert.Empty(new ShoppingList([], [7]).MovedStaples);
    }
}
