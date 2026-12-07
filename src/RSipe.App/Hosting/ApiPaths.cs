namespace RSipe.App.Hosting;

/// <summary>
/// Tells JSON paths apart from pages, for the security headers and the error responses.
/// </summary>
public static class ApiPaths
{
    public const string Prefix = "/api";

    /// <summary>
    /// Returns <see langword="true"/> for <c>/api</c> and every path below it.
    /// </summary>
    public static bool IsApi(PathString path) =>
        path.StartsWithSegments(Prefix, StringComparison.OrdinalIgnoreCase);
}
