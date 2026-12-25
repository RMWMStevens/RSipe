using Microsoft.AspNetCore.Components;
using RSipe.Client.Services;
using RSipe.Lib.Food;

namespace RSipe.Client.Pages;

// The guest rules of the recipe page: a recipe opened with them from a card or a week plan meal checks them too.
public partial class RecipePage
{
    // "1" in the address of a recipe opened from a card while a guest filter was on.
    [SupplyParameterFromQuery(Name = "guests")]
    public string? GuestsAddress { get; set; }

    // The week plan meal the recipe was opened from. Read as text, like the variation.
    [SupplyParameterFromQuery(Name = "meal")]
    public string? MealAddress { get; set; }

    private int? MealNumber => int.TryParse(MealAddress, out var meal) ? meal : null;

    private string? GuestMarker => GuestRulesStore.Marker(GuestsAddress, MealNumber);

    private GuestRules? Guests => GuestStore.RulesOf(Id, GuestMarker);

    // The rules every check of this page reads: the member's, and the guests' when the recipe has any.
    private CheckedFoodRules CheckedRules => GuestStore.CheckedFor(Id, GuestMarker, FoodStore.Checked);

    // The meal's rules arrived.
    private void CheckAgain()
    {
        if (_recipe is not null)
        {
            ApplyVariation();
        }
    }

    // A chip's cross: the rule stops for this recipe only.
    private void StopGuestRule(GuestRules rule)
    {
        GuestStore.Stop(Id, GuestMarker, rule);
        CheckAgain();
    }
}
