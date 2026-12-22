using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The client ships without time zone data (InvariantTimezone), so .NET's local time in the browser is UTC, without an
/// error. Code that runs there asks the browser for the device's day (Services/BrowserToday.cs). A text scan.
/// </summary>
public sealed partial class ClientLocalTimeTests
{
    private static readonly string[] Skipped = ["bin", "obj"];

    [Fact]
    public void NoBrowserCode_AsksDotNetForLocalTime()
    {
        var root = Repository.Root();
        var offenders = new[] { "src/RSipe.Client", "src/RSipe.Lib" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(file => !file.Split('/').Any(Skipped.Contains))
            .SelectMany(file => File.ReadLines(Path.Combine(root, file))
                .Select((line, index) => (line, number: index + 1))
                .Where(entry => LocalTime().IsMatch(entry.line))
                .Select(entry => $"{file}:{entry.number}"))
            .ToList();

        Assert.True(offenders.Count == 0, $"The browser has no time zone data, ask BrowserToday instead: {string.Join(", ", offenders)}.");
    }

    [GeneratedRegex(@"\b(ToLocalTime|DateTime\.Now|DateTime\.Today|DateTimeOffset\.Now|LocalDateTime|GetLocalNow|TimeZoneInfo)\b")]
    private static partial Regex LocalTime();
}
