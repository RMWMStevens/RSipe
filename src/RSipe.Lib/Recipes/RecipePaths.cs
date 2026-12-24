namespace RSipe.Lib.Recipes;

/// <summary>The paths of the recipe API, for the server and the client.</summary>
public static class RecipePaths
{
    public const string Recipes = "/api/v1/recipes";
    public const string Ingredients = "/api/v1/ingredients";
    public const string Cooks = "/api/v1/recipes/cooks";

    /// <summary>The caller's own contributed variations, for the Account page.</summary>
    public const string MyVariations = "/api/v1/recipes/variations";

    public static string Recipe(int id) => $"{Recipes}/{id}";

    /// <summary>Adds a contributed variation to the recipe (POST).</summary>
    public static string Variations(int id) => $"{Recipes}/{id}/variations";

    /// <summary>One contributed variation: save (PUT) or remove (DELETE).</summary>
    public static string Variation(int id, int variationId) => $"{Recipes}/{id}/variations/{variationId}";

    public static string Publish(int id) => $"{Recipes}/{id}/publish";

    /// <summary>Counts the caller's opening of the recipe page (POST).</summary>
    public static string Views(int id) => $"{Recipes}/{id}/views";

    /// <summary>The caller's pin on the recipe: pin (PUT) or unpin (DELETE).</summary>
    public static string Pin(int id) => $"{Recipes}/{id}/pin";

    /// <summary>The caller's notes about ingredients the admin swapped in the recipe: close them (DELETE).</summary>
    public static string Replaced(int id) => $"{Recipes}/{id}/replaced";

    /// <summary>The caller's add of someone else's recipe to their own recipes: add (PUT) or remove (DELETE).</summary>
    public static string Add(int id) => $"{Recipes}/{id}/add";

    /// <summary>The caller's note on the recipe: save it (PUT) or delete it (DELETE). Both answer the notes the caller reads.</summary>
    public static string Note(int id) => $"{Recipes}/{id}/note";

    /// <summary>The caller's rating of the recipe: save it (PUT) or delete it (DELETE). Both answer the ratings the caller reads.</summary>
    public static string Rating(int id) => $"{Recipes}/{id}/rating";

    /// <summary>
    /// The cooked marks of the recipe: the people the caller can mark (GET, with the <c>eating</c> pick), a save (PUT)
    /// or an undo of a save's rows (DELETE, with the row ids as <c>rows</c>).
    /// </summary>
    public static string Cooked(int id) => $"{Recipes}/{id}/cooked";

    /// <summary>The recipe's history: its older versions, for the author.</summary>
    public static string History(int id) => $"{Recipes}/{id}/history";

    /// <summary>One older version (GET).</summary>
    public static string Revision(int id, int revisionId) => $"{Recipes}/{id}/history/{revisionId}";

    /// <summary>Puts an older version back (POST).</summary>
    public static string Restore(int id, int revisionId) => $"{Recipes}/{id}/history/{revisionId}/restore";

    /// <summary>The translated texts of the recipe that read in <paramref name="language"/> (<c>nl</c> or <c>en</c>): read (GET) or correct (PUT).</summary>
    public static string Translation(int id, string language) => $"{Recipes}/{id}/translation/{language}";
}
