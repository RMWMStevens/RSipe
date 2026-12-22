using System.Text.Json;
using RSipe.Client.Components;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

// A new recipe that starts as a copy of another member's recipe.
public sealed partial class RecipeEditor
{
    // The recipe page a copy was started from. It stays after Close, because page 1's Back reads it then.
    private string? _copiedFrom;

    // The form of a copy as it was made, so a change since then shows.
    private string? _copyAsMade;

    /// <summary>True for a copy that is not saved and that nobody changed: dropping it loses nothing that was typed.</summary>
    public bool IsUntouchedCopy => Id is null && Draft is { BasedOn: not null } && Serialized(Draft) == _copyAsMade;

    private static string Serialized(RecipeDraft draft) => JsonSerializer.Serialize(StoredForm.Of(draft), DeviceJsonContext.Default.StoredForm);

    /// <summary>
    /// Returns where Back on page 1 of a new recipe goes: for a copy, the recipe it is made from, else the list.
    /// </summary>
    public string NewBackHref => _copiedFrom ?? "";

    private static string? PageOf(RecipeBasedOn? basedOn) => basedOn?.RecipeId is { } id ? $"recipes/{id}" : null;

    /// <summary>
    /// Starts a new recipe filled with another member's recipe, dropping anything typed before. Nothing is saved yet, and no
    /// photo comes along.
    /// </summary>
    /// <param name="source">The recipe as the server sent it.</param>
    /// <param name="shown">The text on screen: <paramref name="source"/> itself, or its translation into the app's language.</param>
    /// <param name="variations">The positions of the author's variations that come along.</param>
    /// <param name="from">The address of the page the copy starts on, for Back.</param>
    public void StartCopy(RecipeDetails source, RecipeDetails shown, IReadOnlyCollection<int> variations, string? from = null)
    {
        // The empty form is marked, so the copy counts as typing and the device keeps it.
        StartNew();
        var draft = DraftOf(shown with { Variations = [.. shown.Variations.Where((_, position) => variations.Contains(position))] });
        if (!ReferenceEquals(source, shown))
        {
            draft.Language = RecipeText.Language;
        }

        draft.BasedOn = new RecipeBasedOn(source.Id, source.Name, source.AuthorName, source.Language);
        // As after a scan: the first save asks Open Food Facts for the box photo.
        draft.BoxPhotoFromProduct = draft.Source == SourceKind.Product && draft.SourceBarcode.Length > 0;
        Draft = draft;
        _copyAsMade = Serialized(draft);
        _copiedFrom = from ?? PageOf(draft.BasedOn);
    }
}
