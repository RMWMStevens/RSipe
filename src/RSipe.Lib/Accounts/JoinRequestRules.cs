using RSipe.Lib.Text;

namespace RSipe.Lib.Accounts;

/// <summary>A request to join as it is stored: cleaned and checked.</summary>
public sealed record JoinRequestFields(string Name, string Email, string Knows, string Note, MailLanguage Language);

/// <summary>The rules of a request to join. See docs/features/join-requests.md.</summary>
public static class JoinRequestRules
{
    public const int NoteMax = 300;

    /// <summary>
    /// Cleans and checks a request. Returns the fields to store, or else why it is refused. A name, the known name or a
    /// message with a link, email address or phone number is refused: strangers write them, and the admin reads them.
    /// </summary>
    public static (JoinRequestFields? Fields, JoinRefusal? Refusal) Read(JoinRequestRequest request)
    {
        var name = InvisibleText.Remove(request.Name)?.Trim();
        if (!SignInRules.IsValidName(name))
            return (null, new JoinRefusal("name"));
        if (ContactDetails.Find(name) is { } inName)
            return (null, Refusal("name", inName));

        var email = request.Email?.Trim();
        if (!EmailAddress.IsValid(email))
            return (null, new JoinRefusal("email"));

        var knows = InvisibleText.Remove(request.Knows)?.Trim();
        if (!SignInRules.IsValidName(knows))
            return (null, new JoinRefusal("knows"));
        if (ContactDetails.Find(knows) is { } inKnows)
            return (null, Refusal("knows", inKnows));

        var note = InvisibleText.Remove(request.Note)?.ReplaceLineEndings("\n").Trim() ?? "";
        if (note.Length > NoteMax)
            return (null, new JoinRefusal("note"));
        if (ContactDetails.Find(note) is { } inNote)
            return (null, Refusal("note", inNote));

        if (request.Language is not ("nl" or "en"))
            return (null, new JoinRefusal("language"));

        return (new JoinRequestFields(name!, EmailAddress.Normalize(email!), knows!, note, MailLanguages.From(request.Language)), null);
    }

    private static JoinRefusal Refusal(string field, ContactFind find) => new(
        field,
        find.Kind switch
        {
            ContactKind.Email => "email",
            ContactKind.Phone => "phone",
            _ => "link",
        },
        find.Bit);
}
