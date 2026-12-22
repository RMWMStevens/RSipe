namespace RSipe.App.Push;

/// <summary>
/// The words of the push that a photo import sends when its read ends, in Dutch or English. The server has no .resx files, so
/// the words are here. The name of a recipe without one is the Home card's (`JobNoName` in Resources/ImportStrings.resx).
/// </summary>
public static class ImportNoticeText
{
    /// <summary>The page a tap opens: Home, under the app's base path.</summary>
    public const string Opens = "/app/";

    // Check new push words on a phone first (docs/features/group-invitation-notices.md, "Checks"): Chrome on Android shows its own
    // "Possible spam" warning in place of some, such as the failed title "Recipe could not be read" and most bodies that name a
    // reason. The check is Chrome's own, on the device; what it reacts to is not documented.
    public static string Title(string language, bool done) => (language == "nl", done) switch
    {
        (true, true) => "Recept klaar om te controleren",
        (true, false) => "Foto-import mislukt",
        (false, true) => "Recipe ready to check",
        (false, false) => "Photo import failed",
    };

    /// <summary>The recipe's name for a done read (a text of its own when the read has none), and a hint for a failed one.</summary>
    public static string Body(string language, bool done, string? recipeName)
    {
        var nl = language == "nl";
        if (!done)
            return nl ? "Open RSipe om te zien waarom." : "Open RSipe to see why.";

        return string.IsNullOrWhiteSpace(recipeName) ? (nl ? "Recept van foto" : "Recipe from photo") : recipeName.Trim();
    }

    /// <summary>One tag per job, apart from the tags of the freezer reminder and the invitations.</summary>
    public static string Tag(int jobId) => $"rsipe-import-{jobId}";
}
