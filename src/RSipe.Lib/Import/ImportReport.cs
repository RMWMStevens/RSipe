namespace RSipe.Lib.Import;

/// <summary>What came in, for the banner on page 1 of the editor.</summary>
/// <param name="Ingredients">How many ingredient lines the draft holds.</param>
/// <param name="Steps">How many steps the draft holds.</param>
/// <param name="UsConverted">How many US amounts and °F temperatures were turned into metric ones.</param>
/// <param name="Cut">How many lines, steps or texts were dropped or shortened to fit the save limits.</param>
/// <param name="AiNotAvailable">True when the AI was not available and the browser parser read the text: the banner says to check it well.</param>
public sealed record ImportReport(int Ingredients, int Steps, int UsConverted, int Cut, bool AiNotAvailable = false);
