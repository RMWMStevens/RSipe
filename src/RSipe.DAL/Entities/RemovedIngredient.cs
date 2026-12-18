namespace RSipe.DAL.Entities;

/// <summary>
/// An ingredient that is gone from the catalogue. It keeps the old id and both names (normalized). An editor that was open
/// during the remove, and a name typed later, find the ingredient that took its place. A later seed skips a row with
/// one of these names. <see cref="ReplacedById"/> is empty when nothing used the ingredient and no replacement was named:
/// the row then only blocks the seed. When the replacement goes in its turn, its rows point to the next one.
/// </summary>
public sealed class RemovedIngredient
{
    public int Id { get; set; }

    /// <summary>The id the ingredient had. Unique.</summary>
    public int OldId { get; set; }

    public string? NameNlNormalized { get; set; }

    public string? NameEnNormalized { get; set; }

    public int? ReplacedById { get; set; }

    public DateTime RemovedAt { get; set; }
}
