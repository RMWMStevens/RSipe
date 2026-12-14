namespace RSipe.DAL.Entities;

/// <summary>
/// The machine translation of one text of a recipe or of a contributed variation. The text is named by <see cref="Key"/>, its
/// position in the recipe (<c>RecipeTexts</c>), not by a row id: a save re-creates the lines and steps. The translation shows only while
/// the original still has the fingerprint <see cref="SourceHash"/>.
/// </summary>
public sealed class TextTranslation
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    /// <summary>Set for a text of a contributed variation, empty for a text of the recipe itself.</summary>
    public int? ContributionId { get; set; }

    public string Key { get; set; } = "";

    /// <summary>The fingerprint (<c>TextHash</c>) of the original this translation was made from.</summary>
    public string SourceHash { get; set; } = "";

    public string Text { get; set; } = "";

    /// <summary><see cref="Text"/> as <c>TextNormalizer</c> writes it; only for the recipe's name, so search finds a recipe by its translated name.</summary>
    public string? TextNormalized { get; set; }
}
