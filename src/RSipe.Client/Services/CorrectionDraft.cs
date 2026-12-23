using RSipe.Lib.Translation;

namespace RSipe.Client.Services;

/// <summary>
/// One field of the correction page as it is edited: what the API sent (the original, what shows, the machine's text) and the
/// typed text.
/// </summary>
public sealed class CorrectionDraft(string id, CorrectionField field)
{
    /// <summary>The field's id in the markup: the owner and the original's fingerprint.</summary>
    public string Id { get; } = id;

    public CorrectionField Field { get; private set; } = field;

    public string Text { get; set; } = field.Translation;

    /// <summary>True when the member typed something else than what shows: a save sends only these.</summary>
    public bool IsChanged => Text != Field.Translation;

    /// <summary>
    /// Returns the drafts of one owner's fields. After a reload (<paramref name="previous"/>), a field whose original is the same
    /// keeps what was typed. An untouched one takes the new translation, or the next save would put the old one back over another
    /// member's correction.
    /// </summary>
    public static List<CorrectionDraft> Of(string owner, IEnumerable<CorrectionField> fields, IReadOnlyList<CorrectionDraft>? previous = null) =>
    [
        .. fields.Select(field =>
        {
            // Without the colons an id should not hold.
            var id = $"{owner}:{field.Hash}".Replace(':', '-');
            var kept = previous?.FirstOrDefault(draft => draft.Id == id && draft.Field.Original == field.Original);
            if (kept is null)
                return new CorrectionDraft(id, field);
            if (!kept.IsChanged)
            {
                kept.Text = field.Translation;
            }
            kept.Field = field;
            return kept;
        }),
    ];
}
