using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The order the member picked for the Find page, apart from the start screen's. It starts on "Popular": the recipes
/// other members use most are the useful start there.
/// </summary>
public sealed class FindSortChoice(BrowserStorage storage) : RecipeSortChoice(storage)
{
    protected override string StorageKey => "rsipe.find-sort";

    protected override RecipeSortBy Fallback => RecipeSortBy.Popular;
}
