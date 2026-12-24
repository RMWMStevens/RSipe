using System.Reflection;
using System.Text.Json.Serialization;

namespace RSipe.Lib.Tests;

/// <summary>
/// The JSON context keeps the fast write path out of the first download: the context default
/// is <c>Metadata</c>, and no type sets another <c>GenerationMode</c> on its
/// <c>JsonSerializable</c> attribute (RSipeJsonContext's comment, docs/features/download-size.md).
/// Default and Serialization both generate the fast writer, so the tests fail on either, and
/// name the type that sets one.
/// </summary>
public sealed class RSipeJsonContextTests
{
    [Fact]
    public void TheContextDefault_IsMetadata()
    {
        var options = typeof(RSipeJsonContext).GetCustomAttribute<JsonSourceGenerationOptionsAttribute>();

        Assert.Equal(JsonSourceGenerationMode.Metadata, options?.GenerationMode);
    }

    [Fact]
    public void NoType_SetsAGenerationModeOtherThanMetadata()
    {
        var fast = CustomAttributeData.GetCustomAttributes(typeof(RSipeJsonContext))
            .Where(data => data.AttributeType == typeof(JsonSerializableAttribute))
            .Where(data => data.NamedArguments.Any(argument =>
                argument.MemberName == nameof(JsonSerializableAttribute.GenerationMode)
                && (JsonSourceGenerationMode)argument.TypedValue.Value! != JsonSourceGenerationMode.Metadata))
            .Select(data => ((Type)data.ConstructorArguments[0].Value!).Name)
            .ToList();

        Assert.True(fast.Count == 0, $"These types set a GenerationMode other than Metadata: {string.Join(", ", fast)}");
    }
}
