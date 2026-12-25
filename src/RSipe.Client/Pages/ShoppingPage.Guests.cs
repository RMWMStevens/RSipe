using RSipe.Client.Services;
using RSipe.Lib.Food;

namespace RSipe.Client.Pages;

// The guests of the recipes on the shopping list (ShoppingStore.GuestsOf): a recipe's lines swap for them too, so the list
// buys what its page shows. Docs: docs/features/guest-rules.md.
public partial class ShoppingPage
{
    // The guest rules of each meal the list names; a meal that is gone or has none gives none.
    private readonly Dictionary<int, GuestRules> _mealGuests = [];

    // False until the meals are read or their read failed: no lines before.
    private bool _guestsSettled;
    private bool _guestsFailed;

    // True when a recipe on the list has guests: the sum may need the swaps also when the member has no rules.
    private bool HasGuests => Shopping.Picks.Any(pick => Shopping.GuestsOf(pick.RecipeId) is not null);

    private async Task SettleGuestsAsync()
    {
        _guestsSettled = false;
        var failed = false;
        try
        {
            var meals = Shopping.Picks.SelectMany(pick => Shopping.GuestsOf(pick.RecipeId)?.Meals ?? []).Distinct().ToArray();
            var results = await Task.WhenAll(meals.Select(Week.MealAsync));
            for (var index = 0; index < meals.Length; index++)
            {
                switch (results[index])
                {
                    case { Value: { } meal }:
                        _mealGuests[meals[index]] = meal.Guests ?? GuestRules.None;
                        break;
                    case { Outcome: ApiOutcome.NotFound }:
                        _mealGuests.Remove(meals[index]);
                        break;
                    case { Outcome: ApiOutcome.SignedOut }:
                        await Account.SessionEndedAsync();
                        return;
                    default:
                        failed = true;
                        break;
                }
            }
        }
        catch (Exception exception)
        {
            // Runs in the background, so nobody awaits it: an unexpected error is reported (without the error bar), and the
            // list shows with the notice, not as loading shapes for good.
            ClientErrorLogger.ReportHandled($"Loading the guests for the shopping list failed unexpectedly: {exception.Message}", exception.ToString());
            failed = true;
        }

        _guestsFailed = failed;
        _guestsSettled = true;
        if (_recipes is not null)
        {
            await InvokeAsync(Recompute);
        }
    }

    private async Task RetryGuestsAsync()
    {
        _guestsFailed = false;
        _guestsSettled = false;
        Recompute();
        await SettleGuestsAsync();
    }

    // The member's rules, made as strict as the guests of one recipe on the list.
    private FoodRules RulesFor(int recipeId, FoodRules mine) => Shopping.GuestsOf(recipeId)?.Stricter(mine, _mealGuests) ?? mine;
}
