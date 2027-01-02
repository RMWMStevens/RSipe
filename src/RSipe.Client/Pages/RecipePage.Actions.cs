using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Client.Pages;

// What a tap on the recipe page does: share, pin, "Add to my recipes", print, start cooking, servings, the shopping list and the week plan form.
public partial class RecipePage
{
    private async Task OpenShareAsync()
    {
        if (_share is not null)
        {
            await _share.OpenAsync();
        }
    }

    // Pins or unpins at once and asks the server; when that fails, the state and the pin mark go back and the status line says so.
    private async Task TogglePinAsync()
    {
        if (_pinBusy || _recipe is null)
            return;

        _pinBusy = true;
        _pinTaps++;
        _pinFailed = false;
        _said = null;
        // This recipe, kept before the await: a tap on the timers bar can open another one while the call runs.
        var recipe = _recipe;
        var source = SourceWithNotesAndRatings;
        var id = recipe.Id;
        _pinTapId = id;
        var pin = !_pinned;
        _pinned = pin;
        var result = await (pin ? Recipes.PinAsync(id) : Recipes.UnpinAsync(id));
        _pinBusy = false;
        _pinTaps++;
        if (result.Outcome == ApiOutcome.Ok)
        {
            KeepListInStep(recipe, source, pin);
            // Not after a tap on the timers bar opened another recipe.
            if (_loadedId == id)
            {
                _said = (Text[pin ? "SaidPinned" : "SaidUnpinned", NameInSentence.Mark], recipe.Name, TextLang);
            }

            return;
        }

        // The session ended: forget the member as every other 401 does, and leave the recipe for the sign-in form.
        if (result.Outcome == ApiOutcome.SignedOut)
        {
            if (_loadedId == id)
            {
                _pinned = !pin;
            }
            if (await Account.SessionEndedAsync() && _loadedId == id)
            {
                ShowSignedOut();
            }
            return;
        }

        // Another recipe may have opened meanwhile (a tap on the timers bar): its pin state is not this one.
        if (_loadedId == id)
        {
            _pinned = !pin;
            _pinFailed = true;
        }
    }

    // "Add to my recipes" or "Remove from my recipes" of the "+" menu: the state changes at once and goes back, with a
    // line that says so, when the call fails. The list and the offline copy are AddedRecipes'.
    private async Task ToggleAddedAsync()
    {
        if (_addBusy || _source is null || _recipe is null || _recipe.IsMine)
            return;

        _addBusy = true;
        _addTaps++;
        _addFailed = false;
        var source = SourceWithNotesAndRatings!;
        _addTapId = source.Id;
        var add = !_added;
        _added = add;
        var result = await Adds.SetAsync(source, _recipe.Name, add);
        _addBusy = false;
        _addTaps++;
        if (result.Outcome == ApiOutcome.Ok)
        {
            // Another recipe may have opened meanwhile (a tap on the timers bar): the message is not for that one.
            if (_loadedId == source.Id)
            {
                Messages.Show(Text[add ? "AddedToMyRecipes" : "RemovedFromMyRecipes"]);
            }
            return;
        }

        // The session ended: forget the member as every other 401 does, and leave the recipe for the sign-in form.
        if (result.Outcome == ApiOutcome.SignedOut)
        {
            if (_loadedId == source.Id)
            {
                _added = !add;
            }
            if (await Account.SessionEndedAsync() && _loadedId == source.Id)
            {
                ShowSignedOut();
            }
            return;
        }

        // Another recipe may have opened meanwhile (a tap on the timers bar): its add state is not this one.
        if (_loadedId == source.Id)
        {
            _added = !add;
            _addFailed = true;
        }
    }

    // A 401 on a call made from the page (a pin, an add, a delete, a variation's Remove, the share panel, the replaced note) ends the member's session: the
    // page shows what it shows for a 401 on load ("You are signed out", or the sign-in form), not the recipe.
    private void ShowSignedOut()
    {
        Show(null, fromCopy: false);
        _printFailed = false;
        _outcome = ApiOutcome.SignedOut;
    }

    // A pin of another member's recipe adds it to the list kept on the device (the fresh list follows when the start screen opens).
    // An unpin only clears the pin time: the recipe of a groupmate, or one the member added, stays on the start screen, and the fresh list drops any other.
    private void KeepListInStep(RecipeDetails recipe, RecipeDetails? source, bool pin)
    {
        var pinnedAt = pin ? DateTime.UtcNow : (DateTime?)null;
        ListStore.Change(recipe.Id, listed => listed with { PinnedAt = pinnedAt });

        // The pin time stands in for the publish time until the fresh list replaces this summary.
        if (pin && !recipe.IsMine && source is not null)
        {
            ListStore.AddIfMissing(AddedRecipes.Summary(source, recipe.Name, pinnedAt!.Value, pinnedAt));
        }

        // A recipe that joined the start screen gets its copy now; a pinned recipe of another member that left it loses its copy at the next fresh list.
        if (pin)
        {
            _ = Copies.SyncAsync();
        }
    }

    // The print dialog shows the page as css/print.css lays it out. In an iPhone or iPad Home Screen
    // app that ignores printing, a message says so.
    private async Task PrintAsync()
    {
        // The first line clears an earlier message while this print waits.
        _printFailed = false;

        // Paper shows the recipe as written: the swaps are for the member's own rules, and a printed page is often handed on.
        var swapped = _applied is { SwapsMade.Count: > 0 };
        if (swapped)
        {
            _printAsWritten = true;
            ApplyVariation();
            StateHasChanged();
            await Task.Yield();
        }

        try
        {
            _printFailed = !await BrowserPrint.StartAsync();
        }
        finally
        {
            if (swapped)
            {
                _printAsWritten = false;
                ApplyVariation();
            }
        }
    }

    // Opens cooking mode at the servings picked here. The screen lock is asked for inside this tap
    // (Safari only allows the first request after a tap), so the call goes before the navigation.
    private async Task StartCookingAsync()
    {
        var recipe = _recipe!;
        Cooking.Begin(recipe.Id, recipe.Version, _servings, _variation);
        var screen = Timers.CookingOpenAsync(true);
        // A new history entry on top of this page: the phone's Back button and Close both come back here.
        Navigation.NavigateTo($"recipes/{recipe.Id}/cook{GuestRulesStore.With(RecipeText.WithFrom(RecipeText.VariationQuery(_variation), From), GuestMarker)}", new NavigationOptions { HistoryEntryState = CookingStore.FromRecipePage });
        await screen;
    }

    // "Add to week plan" of the "+" menu: the form opens in a sheet.
    private async Task OpenWeekAsync()
    {
        _returnFocus = Wide.IsWide ? "#wide-action-week" : null;
        if (_weekAdd is not null)
        {
            await _weekAdd.OpenAsync();
        }
    }

    // "Add a note" of the "+" menu: the form opens under the description, with the focus in its field.
    private async Task OpenNoteAsync()
    {
        _returnFocus = Wide.IsWide ? "#wide-action-note" : null;
        if (_noteSection is not null)
        {
            await _noteSection.OpenAsync();
        }
    }

    // The server took a save or a delete of the member's note.
    private void NotesChanged(int id, IReadOnlyList<PersonalNote> notes)
    {
        _savedNotes = (id, notes);
        if (_source?.Id == id)
        {
            _notes = notes;
        }
    }

    // The server took a save or a removal of the member's rating.
    private void RatingsChanged(int id, RecipeRatingsView? ratings)
    {
        _savedRatings = (id, ratings);
        if (_source?.Id == id)
        {
            _ratings = ratings;
        }
    }

    // "Make my own version" of the "+" menu. With variations of the author to choose from, the sheet asks first. Without, the
    // menu is still open: the editor replaces the menu's history entry, so its Back comes here.
    private void Copy()
    {
        if (_recipe!.Variations.Count > 0)
        {
            _copySheet?.Open();
        }
        else
        {
            StartCopy([], replace: !Wide.IsWide);
        }
    }

    private void StartCopyFromSheet(IReadOnlyCollection<int> variations) => StartCopy(variations, replace: false);

    // The copy is made from the text on screen and only fills the editor: the first "Next" there saves it.
    private void StartCopy(IReadOnlyCollection<int> variations, bool replace)
    {
        Editor.StartCopy(_source!, _recipe!, variations, Navigation.ToBaseRelativePath(Navigation.Uri));
        Navigation.NavigateTo("recipes/new", new NavigationOptions { ReplaceHistoryEntry = replace });
    }

    // A notice closed, or a pick ended a conflict: the pressed button is gone, so the focus goes to the recipe's title.
    private async Task FocusTitleAsync()
    {
        if (_title is not null)
        {
            await _title.FocusAsync();
        }
    }

    // The week form or the note form closed: the focus returns to the visible button that opened it.
    private async Task FocusAddAsync()
    {
        if (Wide.IsWide && _returnFocus is { } selector)
        {
            _returnFocus = null;
            await JS.InvokeVoidAsync("rsipe.focus", selector);
            return;
        }

        if (_topRow is not null)
        {
            await _topRow.FocusAddAsync();
        }
    }

    private void SetServings(decimal servings) => _servings = ServingRules.Fit(_recipe!.YieldUnit, _recipe.YieldAmount, servings);

    // Puts the recipe on the shopping list at the servings shown, with the variation shown and whether the swaps are on: the list
    // sums the lines as this page shows them. The message names the variation and "with swaps" when a swap was made.
    private void AddToShopping()
    {
        var recipe = _recipe!;
        var pick = ShoppingVariation.PickOf(_source ?? recipe, _servings, _variation, SwapView.IsOff(recipe.Id, FoodStore));
        var what = RecipeText.ServingsText(Text, recipe.YieldUnit, recipe.YieldAmount, _servings);
        (string Name, string? Lang)? variation = null;
        if (_applied is { } applied)
        {
            // The variation's name has its own language, so the sentence holds its place (NameInSentence).
            if (applied.VariationName is { } name)
            {
                variation = (name, RecipeText.VariationNameLang(_source ?? recipe, recipe, _variation));
                applied = applied with { VariationName = NameInSentence.Mark.ToString() };
            }
            if (RecipeText.VariationAndSwaps(Text, applied) is { } extra)
            {
                what += ", " + extra;
            }
        }

        // A pick that differs only in its shopping day replaces the old one, but the member sees no change.
        var onList = Shopping.Picks.Any(pick.ReadsAs);
        var set = Shopping.Set(pick);
        _shoppingFull = set == ShoppingSet.Full;
        if (!_shoppingFull)
        {
            // The list swaps for the guests of this page: a meal's by its id, so it follows the meal also with a rule
            // stopped here, and the filters' as the rules left.
            Shopping.SetGuests(pick.RecipeId, Guests, MealNumber);
        }

        if (_shoppingFull)
        {
            // An older message would say the opposite of the line in the page.
            Messages.Clear();
            return;
        }

        Messages.Show(new ShortMessage(Text[set switch
        {
            ShoppingSet.Added => "ShoppingAdded",
            ShoppingSet.Changed when !onList => "ShoppingChanged",
            _ => "ShoppingSame",
        }, what])
        {
            Name = variation?.Name,
            Lang = variation?.Lang,
            Button = Text["Open"],
            Pressed = () => Navigation.NavigateTo("shopping"),
        });
    }
}
