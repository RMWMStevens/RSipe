namespace RSipe.Lib.Health;

/// <summary>
/// The body of <c>GET /api/v1/health</c>. <see cref="Version"/> is the app's own build version.
/// </summary>
public sealed record HealthResponse(HealthStatus Status, string Version)
{
    /// <summary>The path that answers with this response, for the server and the client.</summary>
    public const string Path = "/api/v1/health";
}
