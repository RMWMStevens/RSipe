using System.Text.Json;
using System.Text.Json.Serialization;

namespace RSipe.App.ClientErrors;

/// <summary>
/// JSON code generated at build time for the error reports, which only the server reads.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ClientErrorReport))]
internal sealed partial class ClientErrorJsonContext : JsonSerializerContext;
