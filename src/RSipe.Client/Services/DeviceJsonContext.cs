using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>The JSON of what only this device keeps.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DeviceRecipes))]
[JsonSerializable(typeof(IngredientName[]))]
[JsonSerializable(typeof(GramsPerCup[]))]
internal sealed partial class DeviceJsonContext : JsonSerializerContext;
