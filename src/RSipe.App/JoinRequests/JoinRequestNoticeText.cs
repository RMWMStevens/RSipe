namespace RSipe.App.JoinRequests;

/// <summary>
/// The words of the push about new requests to join, in Dutch or English. The server has no .resx files, so the words are
/// here. Check new push words on a phone first (docs/features/group-invitation-notices.md, "Checks").
/// </summary>
public static class JoinRequestNoticeText
{
    /// <summary>The page a tap opens: People, under the app's base path.</summary>
    public const string Opens = "/app/people";

    /// <summary>One tag, so a newer notification replaces the older one.</summary>
    public const string Tag = "rsipe-join-requests";

    public static string Title(string language) => language == "nl" ? "Aanvraag om mee te doen" : "Join request";

    /// <summary>
    /// No name of who asks, and these very words: Chrome showed "Possible spam" in place of a text with one name, and of
    /// "Someone has requested access to RSipe." (checked on a phone, 2026-12-23).
    /// </summary>
    public static string Body(string language) =>
        language == "nl" ? "Er is een nieuwe aanvraag voor RSipe." : "There is a new request to join RSipe.";
}
