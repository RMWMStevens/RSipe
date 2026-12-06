namespace RSipe.Lib.Health;

/// <summary>
/// The body of <c>GET /api/v1/health</c>. <see cref="Version"/> is the app's own build version.
/// </summary>
public sealed record HealthResponse(HealthStatus Status, string Version);
