using RSipe.Client.Components;
using RSipe.Client.Services;

namespace RSipe.Client.Pages;

// "Delete recipe" of the More menu, for the admin on a published recipe: the same question as the author's delete in the
// editor (Pages/Editor/EditBasics.razor).
public partial class RecipePage
{
    private DeleteRecipeDialog? _deleteDialog;
    private bool _deleting;
    private bool _deleteFailed;

    private bool CanDelete => Account.IsAdmin && _recipe is { IsDraft: false };

    private void AskDelete()
    {
        _deleteFailed = false;
        _deleteDialog?.Open();
    }

    private async Task DeleteAsync()
    {
        if (_deleting || _recipe is null)
            return;

        _deleting = true;
        var id = _recipe.Id;
        var result = await Recipes.DeleteAsync(id);
        _deleting = false;
        if (result.IsOk || result.Outcome == ApiOutcome.NotFound)
        {
            // The device drops what it keeps of the recipe, and the page closes unless another recipe opened meanwhile.
            ListStore.Remove(id);
            _ = Copies.RemoveAsync(id);
            Device.Remove(id);
            _ = Photos.RemoveAsync(id);
            if (_loadedId == id)
            {
                Navigation.BackOrTo("");
            }
            return;
        }

        if (result.Outcome == ApiOutcome.SignedOut)
        {
            if (await Account.SessionEndedAsync() && _loadedId == id)
            {
                ShowSignedOut();
            }
            return;
        }

        if (_loadedId == id)
        {
            _deleteFailed = true;
        }
    }
}
