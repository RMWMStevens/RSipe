using System.Reflection;
using System.Text.Json.Serialization;

namespace RSipe.Lib.Tests;

/// <summary>
/// The JSON context keeps the fast write path out of the first download: no type sets
/// <c>GenerationMode = Default</c> on its <c>JsonSerializable</c> attribute, where the context
/// default is Metadata (RSipeJsonContext's comment, docs/features/download-size.md). The test
/// reads the attributes as they are written, so a later type that sets the mode fails here with
/// its name.
/// </summary>
public sealed class RSipeJsonContextTests
{
    [Fact]
    public void NoType_SetsTheFastWriteMode()
    {
        var fast = CustomAttributeData.GetCustomAttributes(typeof(RSipeJsonContext))
            .Where(data => data.AttributeType == typeof(JsonSerializableAttribute))
            .Where(data => data.NamedArguments.Any(argument =>
                argument.MemberName == nameof(JsonSerializableAttribute.GenerationMode)
                && (JsonSourceGenerationMode)argument.TypedValue.Value! == JsonSourceGenerationMode.Default))
            .Select(data => ((Type)data.ConstructorArguments[0].Value!).Name)
            .ToList();

        Assert.True(fast.Count == 0, $"These types set GenerationMode = Default: {string.Join(", ", fast)}");
    }
}
