namespace RSipe.Lib.Ingredients;

/// <summary>
/// A NEVO food as the admin page shows it when it links an ingredient: the code, both names and the energy per 100 g, enough to
/// tell two foods apart. The table stays on the server; the admin page gets only the foods it asks for.
/// </summary>
public sealed record NevoFoodInfo(int Code, string NameNl, string NameEn, decimal Kcal);
