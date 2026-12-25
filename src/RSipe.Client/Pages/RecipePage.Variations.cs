using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Cooking;
using RSipe.Lib.Food;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Pages;

// The picked variation of the recipe page: which one shows, the lines and steps it reads, and the food rules checked against them.
public partial class RecipePage
{
    // Also when the app starts here with nothing kept on the device: who is signed in is known once /api/v1/me answers.
    private void LoadFoodRules()
    {
        if (Account.IsSignedIn)
        {
            _ = FoodStore.EnsureLoadedAsync(Accounts);
            _ = Swaps.EnsureLoadedAsync(SwapCalls);
        }
    }

    // The recipe as the picked variation reads it (the address's, or one that fits the food rules): its lines, its steps in the numbered order, and the amounts in them.
    private void ApplyVariation()
    {
        _appliedFor = VariationNumber;
        _appliedMarker = GuestMarker;
        if (_recipe is not { } recipe)
        {
            _applied = null;
            _steps = null;
            _amounts = null;
            return;
        }

        // A variation that fits the food rules opens on its own, only when the address names none and the member
        // did not pick Original for this recipe (the store keeps that pick, also after removing a contributed variation, until the
        // member picks a variation, opens or saves the food rules, or the session ends, so coming back from cooking mode or a timer keeps it).
        var number = VariationNumber;
        _shownForRules = false;
        if (number is null && !FoodStore.PickedOriginal(recipe.Id) && FoodStore.Loaded)
        {
            var fitting = FitVariation.Pick(CheckedRules.Merged, recipe);
            if (fitting != RecipeVariations.Original)
            {
                number = fitting;
                _shownForRules = true;
            }
        }

        _variation = RecipeVariations.Pick(number, recipe);
        // The checked rules swap the lines they avoid, on top of the variation, unless the member turned the swaps off.
        _applied = _printAsWritten
            ? RecipeVariations.Apply(recipe, _variation, Languages.Recipe)
            : SwapView.Apply(recipe, _variation, FoodStore, CheckedRules, Swaps, Languages.Recipe, RecipeText.Language);
        _swapsAvailable = SwapView.IsOff(recipe.Id, FoodStore) && SwapView.WouldSwap(recipe, _variation, FoodStore, CheckedRules, Swaps, RecipeText.Language);
        _report = FoodRuleReport.Of(CheckedRules, _applied.Lines, recipe.Spice, _applied.Code);
        _steps = CookingSteps.Of(recipe.StepLayout, _applied.Steps);
        _tips = SwapTips.Of(_applied, [.. _steps.Steps.Select(step => step.Text)]);
        _prepAhead = PrepAhead.Of(_steps);
        // Matched each time this runs (a load, a pick, swaps, food rules or translation changed, a print of a swapped
        // recipe). A change of servings does not run it: that only scales the amounts again.
        _amounts = StepAmounts.Of([.. _steps.Steps.Select(step => step.Text)], _applied.PlainLines);
    }

    // A pick drops the address's #step-N: that is where a timers bar row sent the cook, not where the pick should scroll.
    private void PickVariation(int number)
    {
        if (_recipe is { } picked)
        {
            if (number == RecipeVariations.Original)
            {
                FoodStore.PickOriginal(picked.Id);
            }
            else
            {
                // A pick of a variation shows it with the swaps again, also after "Show without swaps".
                FoodStore.UnpickOriginal(picked.Id);
                FoodStore.TurnSwapsOn(picked.Id);
            }
        }

        // The address does not change when the pick is the one it names already (Original, with no variation in it, after
        // the page opened a variation for the food rules): nothing would apply the pick, so it is applied here.
        if ((number == RecipeVariations.Original ? null : number) == VariationNumber)
        {
            ApplyVariation();
            return;
        }

        var uri = Navigation.Uri;
        var fragment = uri.IndexOf('#');
        var address = Navigation.GetUriWithQueryParameters(fragment < 0 ? uri : uri[..fragment], new Dictionary<string, object?> { ["variation"] = number == RecipeVariations.Original ? null : number });
        Navigation.NavigateTo(address, new NavigationOptions { ReplaceHistoryEntry = true });
    }

    // "Show without swaps": the variation shown stays, as in cooking mode. "Original" in the picker shows the recipe as written.
    private void ShowWithoutSwaps()
    {
        if (_recipe is { } shown)
        {
            FoodStore.TurnSwapsOff(shown.Id);
            ApplyVariation();
        }
    }

    // "Show swaps": the checked rules swap the lines again, for the variation the address names or the one that fits.
    private void ShowSwaps()
    {
        if (_recipe is { } shown)
        {
            FoodStore.UnpickOriginal(shown.Id);
            FoodStore.TurnSwapsOn(shown.Id);
            ApplyVariation();
        }
    }

    // A removed contributed variation is gone: the recipe loads again, on the original, at the servings the cook had set.
    private async Task VariationRemovedAsync((string Name, string? Lang) removed)
    {
        _said = (Text["SaidRemoved", NameInSentence.Mark], removed.Name, removed.Lang);
        var servings = _servings;
        PickVariation(RecipeVariations.Original);
        await LoadAsync();
        if (_recipe is not null)
        {
            SetServings(servings);
        }

        // The question and the Remove button are gone: the picked variation ("Original" now) takes the focus, or the
        // recipe's title when no variation is left and the picker is gone too.
        if (_recipe is { Variations.Count: 0, ContributedVariations.Count: 0 })
        {
            await FocusTitleAsync();
        }
        else
        {
            StateHasChanged();
            await JS.InvokeVoidAsync("rsipe.focus", ".variation-picker input:checked");
        }
    }

    // The reader switched between the translation and the original: the same recipe, variation and servings, other texts.
    private void TranslationChanged()
    {
        if (_source is not { } source)
            return;

        _recipe = Translations.View(source);
        ApplyVariation();
        BrowserPrint.SetTitle(_recipe.Name);
    }

    // The rules arrived, or were forgotten: check the lines again, and open the variation that fits them.
    private void OnFoodRulesChanged() => _ = InvokeAsync(() =>
    {
        if (_recipe is not null)
        {
            ApplyVariation();
        }
        StateHasChanged();
    });
}
