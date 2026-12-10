namespace RSipe.App.Sharing;

/// <summary>How opening a code for the public page ended.</summary>
public enum ShareOpenOutcome
{
    Found,
    /// <summary>An unknown or stopped code.</summary>
    Gone,
    /// <summary>The client is over a limit.</summary>
    TooMany,
}
