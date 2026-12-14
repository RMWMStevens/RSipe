using System.Globalization;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using RSipe.Lib.Photos;

namespace RSipe.App.Tests;

/// <summary>
/// The browser makes the photo (<c>photo.js</c>) and the server checks it (<see cref="PhotoLimits"/>), each with its own copy of
/// the limits. A limit that differs gives an upload the server refuses, or a server that lets a bigger photo in than the browser sends.
/// </summary>
public sealed partial class PhotoLimitsScriptTests
{
    [Fact]
    public void PhotoScript_HasTheLimitsOfPhotoLimits()
    {
        var script = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "wwwroot", "js", "photo.js"));
        var constants = Constant().Matches(script).ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());

        Assert.Equal(PhotoLimits.LargeEdge, NumberOf(constants, "LARGE_EDGE"));
        Assert.Equal(PhotoLimits.SmallEdge, NumberOf(constants, "SMALL_EDGE"));
        Assert.Equal(PhotoLimits.LargeBytes, NumberOf(constants, "LARGE_BYTES"));
        Assert.Equal(PhotoLimits.SmallBytes, NumberOf(constants, "SMALL_BYTES"));
        Assert.Equal($"'{PhotoLimits.BundleType}'", constants["BUNDLE_TYPE"]);
    }

    // A number, or a product such as 800 * 1024.
    private static int NumberOf(Dictionary<string, string> constants, string name) =>
        constants[name].Split('*').Select(factor => int.Parse(factor.Trim(), CultureInfo.InvariantCulture)).Aggregate(1, (product, factor) => product * factor);

    [GeneratedRegex(@"^export const (?<name>[A-Z_]+) = (?<value>[^;]+);", RegexOptions.Multiline)]
    private static partial Regex Constant();
}
