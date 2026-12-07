using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Health;

namespace RSipe.Lib;

/// <summary>
/// JSON code generated at build time for the types the server and the client exchange. It works
/// with trimming, and the client starts faster than with reflection.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(double[]))]
public sealed partial class RSipeJsonContext : JsonSerializerContext;
