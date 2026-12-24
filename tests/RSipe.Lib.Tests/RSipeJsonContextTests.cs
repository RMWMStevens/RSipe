using System.Reflection;
using System.Text.Json.Serialization;

namespace RSipe.Lib.Tests;

/// <summary>
/// The JSON context keeps the fast write path out of the first download: no type sets a
/// <c>GenerationMode</c> other than <c>Metadata</c> on its <c>JsonSerializable</c> attribute,
/// where the context default is Metadata (RSipeJsonContext's comment, docs/features/download-size.md).
/// Default and Serialization both generate the fast writer, so the test fails on any mode that
/// is set and is not Metadata, with the type's name.
/// </summary>
public sealed class RSipeJsonContextTests
{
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
