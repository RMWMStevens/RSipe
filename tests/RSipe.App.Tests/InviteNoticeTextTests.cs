using RSipe.App.Push;

namespace RSipe.App.Tests;

// The words of the invitation notice, in English and Dutch.
public sealed class InviteNoticeTextTests
{
    [Theory]
    [InlineData("en", "You are invited to Home")]
    [InlineData("nl", "Je bent uitgenodigd voor Home")]
    public void Title_NamesTheGroup(string language, string title) => Assert.Equal(title, InviteNoticeText.Title(language, "Home"));

    [Theory]
    [InlineData("en", new[] { "Anna" }, "With Anna.")]
    [InlineData("en", new[] { "Anna", "Ben" }, "With Anna and Ben.")]
    [InlineData("en", new[] { "Anna", "Ben", "Cas" }, "With Anna, Ben and Cas.")]
    [InlineData("nl", new[] { "Anna" }, "Met Anna.")]
    [InlineData("nl", new[] { "Anna", "Ben" }, "Met Anna en Ben.")]
    [InlineData("nl", new[] { "Anna", "Ben", "Cas" }, "Met Anna, Ben en Cas.")]
    [InlineData("en", new[] { "A", "B", "C", "D", "E" }, "With A, B, C, D and E.")]
    [InlineData("en", new[] { "A", "B", "C", "D", "E", "F", "G" }, "With A, B, C, D, E and 2 more.")]
    [InlineData("nl", new[] { "A", "B", "C", "D", "E", "F" }, "Met A, B, C, D, E en 1 anderen.")]
    [InlineData("en", new string[0], "")]
    public void Body_ListsThePeopleWhoAccepted(string language, string[] names, string body) => Assert.Equal(body, InviteNoticeText.Body(language, names));

    [Fact]
    public void Notice_HasTheWordsOfTheGroupsPage_InTheLanguageOfTheDevice()
    {
        Assert.Equal(new InviteNotice(3, "Accept", "Decline", "You are now in Home.", "Invitation declined.", "Could not answer. Tap to open RSipe."), InviteNoticeText.Notice("en", 3, "Home"));

        var nl = InviteNoticeText.Notice("nl", 3, "Home");
        Assert.Equal(("Accepteren", "Weigeren", "Je zit nu in Home.", "Uitnodiging geweigerd."), (nl.Accept, nl.Decline, nl.Accepted, nl.Declined));
    }

    [Fact]
    public void ThePush_OfTheLongestNamesAndLetters_StaysUnderTheLimitOfAPush()
    {
        // Group of 60 characters, five names of 50: all letters that the JSON writes as six bytes.
        var group = new string('é', 60);
        var names = Enumerable.Range(0, 6).Select(index => new string((char)('à' + index), 50)).ToList();
        var message = new PushMessage(
            InviteNoticeText.Title("nl", group), InviteNoticeText.Body("nl", names), InviteNoticeText.Tag(2_000_000_000), InviteNoticeText.Notice("nl", 2_000_000_000, group));

        var options = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message, options);

        // The message of one push is at most 3,993 bytes (MessageEncryption.PlaintextMax, in RSipe.Providers.WebPush).
        Assert.True(bytes.Length < 3993, $"The push is {bytes.Length} bytes.");
    }
}
