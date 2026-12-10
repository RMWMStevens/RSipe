namespace RSipe.Lib.Import;

/// <summary>What came in, for the summary line on page 1 of the editor.</summary>
/// <param name="Ingredients">How many ingredient lines the draft holds.</param>
/// <param name="Steps">How many steps the draft holds.</param>
/// <param name="UsConverted">How many US amounts and °F temperatures were turned into metric ones.</param>
/// <param name="Cut">How many lines, steps or texts were dropped or shortened to fit the save limits.</param>
public sealed record ImportReport(int Ingredients, int Steps, int UsConverted, int Cut);
