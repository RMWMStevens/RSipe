namespace RSipe.Lib.Import;

/// <summary>The paths of the import API, for the server and the client.</summary>
public static class ImportPaths
{
    public const string Link = "/api/v1/import/link";

    /// <summary>
    /// One to three photos of one recipe, as an <c>ImportPhotos</c> body. The AI reads them in a background job: the answer is 202
    /// with an <c>ImportJobStarted</c>.
    /// </summary>
    public const string Photo = "/api/v1/import/photo";

    /// <summary>The member's import jobs: GET lists them.</summary>
    public const string Jobs = "/api/v1/import/jobs";

    /// <summary>One job: GET reads a done job, DELETE removes a done or failed one. <c>{0}</c> is its id.</summary>
    public const string Job = "/api/v1/import/jobs/{0}";

    /// <summary>Pasted text, as JSON, read by the AI in a background job: the answer is 202 with an <c>ImportJobStarted</c>.</summary>
    public const string Text = "/api/v1/import/text";

    /// <summary>The grams in a cup, for the ingredients that have a value.</summary>
    public const string GramsPerCup = "/api/v1/ingredients/grams-per-cup";
}
