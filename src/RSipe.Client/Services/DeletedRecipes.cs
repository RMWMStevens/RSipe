namespace RSipe.Client.Services;

/// <summary>What the device keeps of a recipe that was deleted, by its author or by the admin.</summary>
public sealed class DeletedRecipes(RecipeListStore list, RecipeCopies copies, DeviceRecipeStore device, PendingPhotoStore photos)
{
    /// <summary>Drops the recipe from the list, its offline copy, its unsent work and its waiting photos.</summary>
    public void Forget(int id)
    {
        list.Remove(id);
        _ = copies.RemoveAsync(id);
        device.Remove(id);
        _ = photos.RemoveAsync(id);
    }
}
