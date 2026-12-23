namespace RSipe.Client.Services;

/// <summary>
/// The restore that was just made, so the recipe page can say once which version is back. The version page sets it before
/// it goes to the recipe. One per app.
/// </summary>
public sealed class RestoredNotice
{
    private (int RecipeId, DateTime SavedAt)? _restored;

    public void Set(int recipeId, DateTime savedAt) => _restored = (recipeId, savedAt);

    /// <summary>Returns the time of the version restored on this recipe, and forgets the restore, also one of another recipe.</summary>
    public DateTime? Take(int recipeId)
    {
        var restored = _restored;
        _restored = null;
        return restored is var (id, savedAt) && id == recipeId ? savedAt : null;
    }
}
