using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// What <c>RecipeRevisions.Json</c> holds: the recipe in the shape of a save, and the names of its ingredients, so a version
/// can still be read and restored when an ingredient is hidden or gone. A later release reads what an earlier one wrote, so a
/// new field must be optional.
/// </summary>
internal sealed record RecipeRevisionData(RecipeSave Recipe, IReadOnlyList<IngredientName> Names);

// The server's own context: the stored form is no part of what the client downloads.
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RecipeRevisionData))]
internal sealed partial class RevisionJsonContext : JsonSerializerContext;
