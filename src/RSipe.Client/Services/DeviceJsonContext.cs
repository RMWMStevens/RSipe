using System.Text.Json;
using System.Text.Json.Serialization;

namespace RSipe.Client.Services;

/// <summary>The JSON of what only this device keeps.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DeviceRecipes))]
[JsonSerializable(typeof(List<PendingPhoto>))]
internal sealed partial class DeviceJsonContext : JsonSerializerContext;
