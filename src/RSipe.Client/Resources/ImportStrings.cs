namespace RSipe.Client.Resources;

/// <summary>
/// The type <c>IStringLocalizer&lt;ImportStrings&gt;</c> reads the import's UI text with:
/// ImportStrings.resx (English, the fallback) and ImportStrings.nl.resx. They are apart from
/// <see cref="Strings"/> so the import's text changes next to its code. The "Import" button on the
/// recipe list is in <see cref="Strings"/>, as the other buttons of that list are.
/// </summary>
public sealed class ImportStrings;
