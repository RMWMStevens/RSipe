using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Cooking;
using RSipe.Lib.Food;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Pages;

// The loading of cooking mode: the recipe from this session, the offline copy or the server, and the place the cook left.
public partial class CookingPage
{
    private async Task LoadAsync()
    {
        _outcome = null;
        var id = Id;
        var variationNumber = VariationNumber;
        _loadedId = id;
        _loadedFor = variationNumber;
        // An old link to a recipe that was made on this device and has reached the server since.
        if (id < 0 && Device.SentAs(id) is { } sent)
        {
            CookAs(sent);
            return;
        }

        // The page does not wait for the rules: the marks come when they arrive (OnFoodRulesChanged).
        LoadFoodRules();

        // The recipe from this session or the offline copy that is current opens before the server answers (docs/features/loading.md).
        // The call starts first, so reading the copy does not delay it.
        var call = Copies.GetAsync(id);
        var known = _recipe is null ? Copies.Remembered(id) ?? await Copies.CurrentCopyAsync(id) : null;
        // The page closed, or another recipe or variation was asked for while this one loaded: that one wins.
        if (_disposed || id != Id || variationNumber != VariationNumber)
            return;

        if (known is not null)
        {
            _fromCopy = false;
            if (!Open(known, variationNumber))
                return;
        }

        var result = await call;
        if (_disposed || id != Id || variationNumber != VariationNumber)
            return;

        if (_recipe is not null && _source is { } shown && shown.Id == id && RecipeCopies.KeepsShown(shown, result))
        {
            // What is on screen is the server's recipe too, or the server can't be reached: it stays, at the cook's place.
            _outcome = ApiOutcome.Ok;
            _fromCopy = result.FromCopy || result.Value is null;
            // The server's notes all the same: a groupmate's note may be newer than the kept recipe.
            if (!result.FromCopy && result.Value is { } answer)
            {
                _notes = answer.Notes;
            }

            StateHasChanged();
        }
        else
        {
            _outcome = result.Outcome;
            _fromCopy = result.FromCopy;
            if (result.Value is not { } source)
            {
                StateHasChanged();
                return;
            }

            if (!Open(source, variationNumber))
                return;
        }

        // Also when the app starts here and no tap came before: the script loads, and the lock is asked for.
        await Timers.CookingOpenAsync(true);
    }

    // Opens cooking mode on the recipe at its place. Returns false when the variation has nothing to cook: the recipe page opens instead.
    private bool Open(RecipeDetails source, int? variationNumber)
    {
        _source = source;
        _notes = source.Notes;
        var recipe = Translations.View(source);

        var variation = RecipeVariations.Pick(variationNumber, recipe);
        // Before a possible Close: it goes back to the recipe page at this variation.
        _variation = variation;
        // _recipe is not this recipe yet, so not Languages.
        var textLanguage = LineLanguages.For(source, recipe, variation, RecipeText.Language).Recipe;
        var applied = SwapView.Apply(recipe, variation, FoodStore, CheckedRules, Swaps, textLanguage, RecipeText.Language);
        var steps = CookingSteps.Of(recipe.StepLayout, applied.Steps);
        if (steps.Count == 0)
        {
            // Nothing to cook in this variation: the recipe page.
            _history.Close();
            return false;
        }

        var place = Cooking.Find(recipe.Id, recipe.Version, variation);
        // A place kept before batches may hold a value off the batch values (26 pieces): it shows as the nearest one.
        _servings = ServingRules.Fit(recipe.YieldUnit, recipe.YieldAmount, place?.Servings ?? recipe.YieldAmount);
        _screen = place?.Screen.Valid(steps.Count) ?? CookingScreen.Ingredients;
        _history.Start(_screen.Kind == CookingScreenKind.Overview);
        _slide = null;
        _ticked.Clear();
        foreach (var position in place?.Ticked ?? [])
        {
            if (position < applied.Lines.Count)
            {
                _ticked.Add(position);
            }
        }

        _recipe = recipe;
        _applied = applied;
        _report = FoodRuleReport.Of(CheckedRules, applied.Lines, recipe.Spice, applied.Code);
        _steps = steps;
        // "First mention" is the recipe's first, not the first on the screen: the same as on the recipe page.
        _amounts = StepAmounts.Of([.. steps.Steps.Select(step => step.Text)], applied.PlainLines);
        _tips = SwapTips.Of(applied, [.. steps.Steps.Select(step => step.Text)]);
        _swapsAvailable = SwapView.IsOff(recipe.Id, FoodStore) && SwapView.WouldSwap(recipe, variation, FoodStore, CheckedRules, Swaps, RecipeText.Language);
        Cooking.Open(recipe.Id, variation);
        SavePlace();
        _focusHeading = true;
        StateHasChanged();
        return true;
    }

    // The reader switched between the translation and the original: the same recipe and place, other texts.
    private void TranslationChanged()
    {
        if (_source is not { } source)
            return;

        _recipe = Translations.View(source);
        Redraw();
    }

    // The lines, steps, amounts and tips of the recipe shown, worked out again: after a translation, new rules or new swaps, or "Show without swaps".
    private void Redraw()
    {
        if (_recipe is not { } recipe)
            return;

        var applied = SwapView.Apply(recipe, _variation, FoodStore, CheckedRules, Swaps, Languages.Recipe, RecipeText.Language);
        _applied = applied;
        _report = FoodRuleReport.Of(CheckedRules, applied.Lines, recipe.Spice, applied.Code);
        _steps = CookingSteps.Of(recipe.StepLayout, applied.Steps);
        var texts = _steps.Steps.Select(step => step.Text).ToList();
        _amounts = StepAmounts.Of(texts, applied.PlainLines);
        _tips = SwapTips.Of(applied, texts);
        _swapsAvailable = SwapView.IsOff(recipe.Id, FoodStore) && SwapView.WouldSwap(recipe, _variation, FoodStore, CheckedRules, Swaps, RecipeText.Language);
    }
}
