using RSipe.App.Push;
using RSipe.App.Tests.Support;
using RSipe.Providers.WebPush;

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
    [InlineData("nl", new[] { "A", "B", "C", "D", "E", "F" }, "Met A, B, C, D, E en 1 ander.")]
    [InlineData("nl", new[] { "A", "B", "C", "D", "E", "F", "G" }, "Met A, B, C, D, E en 2 anderen.")]
    [InlineData("en", new string[0], "")]
    public void Body_ListsThePeopleWhoAccepted(string language, string[] names, string body) => Assert.Equal(body, InviteNoticeText.Body(language, names));

    [Theory]
    [InlineData("en", "")]
    [InlineData("nl", ".nl")]
    public void Notice_HasTheWordsOfTheGroupsPage_InTheLanguageOfTheDevice(string language, string resourceLanguage)
    {
        // The server has no .resx files and repeats the words of the client's: this keeps the two copies the same.
        var strings = ResourceTexts.Read($"Strings{resourceLanguage}.resx");

        var notice = InviteNoticeText.Notice(language, 3, "Home");

        Assert.Equal((3, strings["GroupAccept"], strings["GroupDecline"], string.Format(strings["GroupAccepted"], "Home"), strings["GroupDeclined"]),
            (notice.GroupId, notice.Accept, notice.Decline, notice.Accepted, notice.Declined));
    }

    [Theory]
    [InlineData("en", "Your answer did not reach RSipe.")]
    [InlineData("nl", "Je antwoord kwam niet aan bij RSipe.")]
    public void Notice_SaysThatAFailedAnswerDidNotArrive(string language, string failed) =>
        Assert.Equal(failed, InviteNoticeText.Notice(language, 3, "Home").Failed);

    [Fact]
    public void Notice_LongestNamesAndLetters_StaysUnderThePushLimit()
    {
        // The longest group name and five display names, all letters that the JSON writes as six bytes.
        var group = new string('é', RSipe.Lib.Groups.GroupRules.NameMax);
        var names = Enumerable.Range(0, 6).Select(index => new string((char)('à' + index), RSipe.Lib.Accounts.SignInRules.NameMax)).ToList();
        var message = new PushMessage(
            InviteNoticeText.Title("nl", group), InviteNoticeText.Body("nl", names), InviteNoticeText.Tag(2_000_000_000), InviteNoticeText.Notice("nl", 2_000_000_000, group));

        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message, PushMessageJsonContext.Default.PushMessage);

        Assert.True(bytes.Length <= MessageEncryption.PlaintextMax, $"The push is {bytes.Length} bytes.");
    }
}
