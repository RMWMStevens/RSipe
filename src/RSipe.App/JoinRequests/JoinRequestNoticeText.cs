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

    /// <summary>Names the newest request, and how many others wait.</summary>
    public static string Body(string language, string name, int others) => (language == "nl", others) switch
    {
        (true, 0) => $"{name} wil meedoen met RSipe.",
        (true, 1) => $"{name} en nog 1 ander willen meedoen met RSipe.",
        (true, _) => $"{name} en {others} anderen willen meedoen met RSipe.",
        (false, 0) => $"{name} wants to join RSipe.",
        (false, 1) => $"{name} and 1 other want to join RSipe.",
        (false, _) => $"{name} and {others} others want to join RSipe.",
    };
}
