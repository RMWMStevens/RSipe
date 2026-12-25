using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the guest rules in the meal form and the warning block (docs/features/guest-rules.md). The client has no
/// component tests, so the markup is read as text.
/// </summary>
public sealed class GuestRulesMarkupTests
{
    private static string Component(string file) =>
        File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Components", file));

    [Fact]
    public void TheMealForm_ShowsTheGuestsOfTheMeal_AsChips_AndSaysWhoCanReadThem()
    {
        var form = Component("WeekMealForm.razor");
        var chips = Component("GuestChips.razor");
        var texts = ResourceTexts.Read("FoodStrings.resx");

        Assert.Contains("_guests = (Meal is null ? Guests : Meal.Guests) ?? GuestRules.None;", form, StringComparison.Ordinal);
        Assert.Contains("@if (!_guests.IsEmpty)", form, StringComparison.Ordinal);
        Assert.Contains("<legend class=\"field-label\">@Food[\"GuestsLegend\"]</legend>", form, StringComparison.Ordinal);
        Assert.Contains("<GuestChips Rules=\"_guests\"", form, StringComparison.Ordinal);
        Assert.Contains("\"GuestsFormNoteFilters\" : \"GuestsFormNote\"", form, StringComparison.Ordinal);
        // One chip for the diet, one per allergen and one per ingredient.
        Assert.Contains("@if (Rules.Diet is { } diet)", chips, StringComparison.Ordinal);
        Assert.Contains("SingleAllergens.Where(allergen => Rules.Allergens.HasFlag(allergen))", chips, StringComparison.Ordinal);
        Assert.Contains("@foreach (var ingredient in Rules.Without)", chips, StringComparison.Ordinal);
        Assert.Equal("Guests", texts["GuestsLegend"]);
        Assert.EndsWith("Everyone who sees this week plan can read it.", texts["GuestsFormNote"], StringComparison.Ordinal);
        Assert.EndsWith("Everyone who sees this week plan can read it.", texts["GuestsFormNoteFilters"], StringComparison.Ordinal);
    }

    [Fact]
    public void TheBlock_WithGuests_ShowsThemUnderTheirHeading()
    {
        var block = Component("FoodRuleBlock.razor");

        Assert.Contains("@if (Guests is { } guests)", block, StringComparison.Ordinal);
        Assert.Contains("<GuestChips Rules=\"guests\" Label=\"@Food[GuestsOfMeal ? \"GuestsAlsoMeal\" : \"GuestsAlso\"]\" Heading", block, StringComparison.Ordinal);
        Assert.Equal("Also checked, from your filters:", ResourceTexts.Read("FoodStrings.resx")["GuestsAlso"]);
    }

    [Fact]
    public void TheShoppingPage_ReadsAMealsGuestsAgainAfterTheWeekPagesUndo()
    {
        var page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "ShoppingPage.razor"));

        Assert.Contains("Week.Restored += OnMealRestored;", page, StringComparison.Ordinal);
        Assert.Contains("Week.Restored -= OnMealRestored;", page, StringComparison.Ordinal);
        Assert.Contains("OnMealRestored(RSipe.Lib.Week.WeekMeal meal) => _ = InvokeAsync(SettleGuestsAsync);", page, StringComparison.Ordinal);
    }
}
