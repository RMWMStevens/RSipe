namespace RSipe.Lib.Import;

/// <summary>
/// A recipe as a page or a text gave it, before any line is read: names and numbers as found, each
/// ingredient as one line of text. The server returns it for a link; the browser, the AI reader and the
/// server's parser build it from pasted text. <see cref="ImportDraftBuilder"/> turns it into a draft.
/// </summary>
/// <param name="Name">The recipe's name; empty when none was found.</param>
/// <param name="Description">The recipe's short text, or <see langword="null"/>.</param>
/// <param name="YieldAmount">How many it serves, or <see langword="null"/> when unknown.</param>
/// <param name="ReadyInMinutes">The total time, or <see langword="null"/> when unknown.</param>
/// <param name="SourceName">The site's name for a link import.</param>
/// <param name="SourceLink">The link the recipe came from, as the member gave it.</param>
/// <param name="Ingredients">The ingredient lines, in order.</param>
/// <param name="Steps">The steps, in order, one text each.</param>
/// <param name="Language">
/// The language the recipe is in, as <c>nl</c> or <c>en</c>: what the page says (its JSON-LD <c>inLanguage</c>), or for a
/// pasted text the language the member picked or the one the AI read; <see langword="null"/> when there is neither.
/// </param>
public sealed record ImportedRecipe(
    string Name,
    string? Description,
    int? YieldAmount,
    int? ReadyInMinutes,
    string? SourceName,
    string? SourceLink,
    IReadOnlyList<ImportedLine> Ingredients,
    IReadOnlyList<string> Steps,
    string? Language = null);
