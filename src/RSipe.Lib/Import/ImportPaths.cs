namespace RSipe.Lib.Import;

/// <summary>The paths of the import API, for the server and the client.</summary>
public static class ImportPaths
{
    public const string Link = "/api/v1/import/link";

    /// <summary>One photo, as an <c>image/jpeg</c> body, read by the AI.</summary>
    public const string Photo = "/api/v1/import/photo";

    /// <summary>Pasted text that has no headings, as JSON, read by the AI.</summary>
    public const string Text = "/api/v1/import/text";

    /// <summary>The grams in a cup, for the ingredients that have a value.</summary>
    public const string GramsPerCup = "/api/v1/ingredients/grams-per-cup";
}
