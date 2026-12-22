using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Converters for <see cref="DeviceJsonContext"/> that use the JSON code of <see cref="RSipeJsonContext"/>, so the
/// download holds the code of a shared type once.
/// </summary>
internal static class SharedJson
{
    public sealed class Save() : Of<RecipeSave>(RSipeJsonContext.Default.RecipeSave);

    public sealed class Ingredient() : Of<IngredientName>(RSipeJsonContext.Default.IngredientName);

    public abstract class Of<T>(JsonTypeInfo<T> type) : JsonConverter<T>
    {
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize(ref reader, type);

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value, type);
    }
}
