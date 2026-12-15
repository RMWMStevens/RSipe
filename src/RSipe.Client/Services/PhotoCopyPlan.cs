using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What the sync must do to bring the kept photos in line with the start screen's list and the copies.</summary>
/// <param name="Fetch">The photo paths to fetch: the small files first (the cards show those), then the large ones.</param>
/// <param name="Delete">The kept photo paths that nothing on the start screen names.</param>
public sealed record PhotoCopyPlan(IReadOnlyList<string> Fetch, IReadOnlyList<string> Delete)
{
    /// <summary>
    /// Works out which photos to keep: the small and the large file of every photo a recipe on the list shows (its card photo) or
    /// names in its copy (its dish and box photo). A photo's name changes with the photo, so a path that is kept is never stale.
    /// </summary>
    public static PhotoCopyPlan Of(IReadOnlyList<RecipeSummary> list, IReadOnlyDictionary<int, RecipeCopyInfo> copies, IReadOnlySet<string> kept)
    {
        var photos = new List<(int Id, string Name)>();
        foreach (var recipe in list)
        {
            var names = new List<string?> { recipe.PhotoName };
            if (copies.TryGetValue(recipe.Id, out var copy))
            {
                names.AddRange([copy.DishPhoto, copy.BoxPhoto]);
            }

            foreach (var name in names.OfType<string>().Distinct())
            {
                photos.Add((recipe.Id, name));
            }
        }

        var wanted = photos.Select(photo => PhotoPaths.Image(photo.Id, photo.Name, small: true))
            .Concat(photos.Select(photo => PhotoPaths.Image(photo.Id, photo.Name)))
            .ToList();
        var wantedSet = wanted.ToHashSet();
        return new PhotoCopyPlan([.. wanted.Where(path => !kept.Contains(path))], [.. kept.Where(path => !wantedSet.Contains(path)).Order()]);
    }
}
