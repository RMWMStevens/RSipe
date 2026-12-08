using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Health;
using RSipe.Lib.Recipes;

namespace RSipe.Lib;

/// <summary>
/// JSON code generated at build time for the types the server and the client exchange. It works
/// with trimming, and the client starts faster than with reflection. Enums are written as their
/// names, so a body stays readable and a renumbered enum can't change its meaning.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(RecipeSummary[]))]
[JsonSerializable(typeof(RecipeDetails))]
[JsonSerializable(typeof(RecipeSave))]
[JsonSerializable(typeof(IngredientName[]))]
[JsonSerializable(typeof(ValidationProblemBody))]
public sealed partial class RSipeJsonContext : JsonSerializerContext;
