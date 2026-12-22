namespace RSipe.App.Push;

/// <summary>
/// The words of the invitation notice, in Dutch or English. The button and outcome words are the ones of the Groups page
/// (Resources/Strings.resx); the server has no .resx files, so they are repeated here.
/// </summary>
public static class InviteNoticeText
{
    // Check new words on a phone first (see ImportNoticeText): Chrome shows "Possible spam" in place of "Uitnodiging geweigerd.".

    // A push holds under 4 KB, and the JSON writes a letter such as é as six bytes: with a group name of 60 characters
    // and names of 80, five names fit with room to spare.
    private const int NamesMax = 5;

    public static string Title(string language, string group) =>
        language == "nl" ? $"Je bent uitgenodigd voor {group}" : $"You are invited to {group}";

    /// <summary>
    /// "With Anna and Ben." The names are the people who accepted; more than <see cref="NamesMax"/> end with "and 2 more".
    /// Returns an empty text for no names.
    /// </summary>
    public static string Body(string language, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return "";
        }

        var nl = language == "nl";
        var shown = names.Take(NamesMax).ToList();
        var more = names.Count - shown.Count;
        var list = more > 0
            ? string.Join(", ", shown) + (nl ? (more == 1 ? " en 1 ander" : $" en {more} anderen") : $" and {more} more")
            : shown.Count == 1
                ? shown[0]
                : string.Join(", ", shown.SkipLast(1)) + (nl ? " en " : " and ") + shown[^1];
        return (nl ? "Met " : "With ") + list + ".";
    }

    /// <summary>What the service worker needs to answer the invitation, in the device's language.</summary>
    public static InviteNotice Notice(string language, int groupId, string group) => language == "nl"
        ? new InviteNotice(groupId, "Accepteren", "Weigeren", $"Je zit nu in {group}.", "Uitnodiging afgewezen.", "Je antwoord kwam niet aan bij RSipe.")
        : new InviteNotice(groupId, "Accept", "Decline", $"You are now in {group}.", "Invitation declined.", "Your answer did not reach RSipe.");

    /// <summary>One tag per group, apart from the tag of the freezer reminder.</summary>
    public static string Tag(int groupId) => $"rsipe-invite-{groupId}";
}
