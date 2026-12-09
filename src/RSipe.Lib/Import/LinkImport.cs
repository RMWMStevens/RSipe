namespace RSipe.Lib.Import;

/// <summary>The paths of the import API, for the server and the client.</summary>
public static class ImportPaths
{
    public const string Link = "/api/v1/import/link";

    /// <summary>The grams in a cup, for the ingredients that have a value.</summary>
    public const string GramsPerCup = "/api/v1/ingredients/grams-per-cup";
}

/// <summary>The body of a link import: the address of the recipe page.</summary>
public sealed record LinkImportRequest(string? Url);

/// <summary>Why a link import found no recipe. Each reason has its own message in the app.</summary>
public enum LinkImportReason
{
    /// <summary>Not an http or https address, or too long.</summary>
    BadLink,

    /// <summary>The address points to a machine inside a network, which RSipe does not fetch from.</summary>
    NotAllowed,

    /// <summary>The site answered with an error, such as 403 for a visitor that is not a browser.</summary>
    Refused,

    /// <summary>No answer in time, or the connection failed.</summary>
    Unreachable,

    /// <summary>The page is larger than the limit.</summary>
    TooBig,

    /// <summary>The page loaded, but holds no recipe data.</summary>
    NoRecipe,
}

/// <summary>The answer of a link import: the recipe, or the reason there is none.</summary>
public sealed record LinkImportAnswer(ImportedRecipe? Recipe, LinkImportReason? Reason);

/// <summary>The grams in one cup of a catalogue ingredient, for turning a cup into grams.</summary>
public sealed record GramsPerCup(int IngredientId, int Grams);
