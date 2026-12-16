using System.Text.Json;
using RSipe.App.Push;
using RSipe.Lib.Week;
using RSipe.Providers.WebPush;

namespace RSipe.App.Tests;

// The lines of a freezer reminder: the words, and the limits that keep the message inside a push.
public sealed class ReminderTextTests
{
    private static ThawItem Frozen(string recipe, int portions) => new(ThawKind.Portions, 1, recipe, null, portions);

    private static string Body(string language, params ThawItem[] items) => ReminderText.Body(language, [new PlanThaw(null, items)]);

    [Theory]
    [InlineData("en", 1, "Chili: 1 portion")]
    [InlineData("en", 3, "Chili: 3 portions")]
    [InlineData("nl", 1, "Chili: 1 portie")]
    [InlineData("nl", 3, "Chili: 3 porties")]
    // A recipe in pieces or tins has no portions to name.
    [InlineData("en", 0, "Chili")]
    public void AFrozenPart_NamesItsPortions(string language, int portions, string line) =>
        Assert.Equal(line, Body(language, Frozen("Chili", portions)));

    [Fact]
    public void MoreThanTwelveLines_EndsWithAnEllipsis()
    {
        var lines = Body("en", [.. Enumerable.Range(1, 13).Select(number => Frozen($"Recipe {number}", 2))]).Split('\n');

        Assert.Equal((13, "Recipe 12: 2 portions", "…"), (lines.Length, lines[11], lines[12]));
    }

    [Fact]
    public void ALongLine_IsCut_NeverInsideACharacter()
    {
        Assert.Equal(new string('a', 100) + "…", Body("en", Frozen(new string('a', 120), 0)));
        // The 100th character starts an emoji of two halves: both go.
        Assert.Equal(new string('a', 99) + "…", Body("en", Frozen(new string('a', 99) + "🍲 stew", 0)));
    }

    [Fact]
    public void TextThatGrowsAsJson_StillFitsInOnePush()
    {
        var name = string.Concat(Enumerable.Repeat("🍲", 60));
        var body = Body("nl", [.. Enumerable.Range(1, 12).Select(_ => Frozen(name, 4))]);

        var payload = JsonSerializer.SerializeToUtf8Bytes(new { title = ReminderText.Title("nl"), body });

        Assert.InRange(payload.Length, 1000, MessageEncryption.PlaintextMax);
        Assert.EndsWith("\n…", body);
    }
}
