namespace RSipe.DAL.Seed;

/// <summary>A row of the NEVO seed file: a food with its energy and main nutrients per 100 g.</summary>
public sealed record NevoFoodSeedRow(int Code, string NameNl, string NameEn, decimal Kcal, decimal Protein, decimal Carbohydrate, decimal Fat);
