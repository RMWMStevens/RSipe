namespace RSipe.DAL.Entities;

/// <summary>
/// A food of the NEVO table (RIVM, version 2025/9.0) with its energy and main nutrients per 100 g, stored as NEVO states
/// them. An ingredient links to one by <see cref="Ingredient.NevoCode"/>. The rows come from a migration and never change.
/// They stay on the server and are not sent to the app. Docs: docs/features/nutrition.md.
/// </summary>
/// <remarks>
/// A few NEVO foods (53, all infant formula and rehydration salts) are stated per 100 ml. RSipe reads them as per 100 g, which counts 1 ml as 1 g.
/// </remarks>
public sealed class NevoFood
{
    /// <summary>The NEVO code. It is the key, so the table holds each food once.</summary>
    public int Code { get; set; }

    public string NameNl { get; set; } = "";

    public string NameEn { get; set; } = "";

    /// <summary>Energy in kcal per 100 g.</summary>
    public decimal Kcal { get; set; }

    /// <summary>Protein in g per 100 g.</summary>
    public decimal Protein { get; set; }

    /// <summary>Available carbohydrate in g per 100 g.</summary>
    public decimal Carbohydrate { get; set; }

    /// <summary>Fat in g per 100 g.</summary>
    public decimal Fat { get; set; }
}
