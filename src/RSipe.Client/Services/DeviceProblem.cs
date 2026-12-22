namespace RSipe.Client.Services;

/// <summary>Why the server did not take a change that waits on the device. Such a change is not sent again by itself.</summary>
public enum DeviceProblem
{
    None,

    /// <summary>It breaks a rule.</summary>
    Refused,

    /// <summary>The recipe is over the size rule.</summary>
    TooLarge,

    /// <summary>The recipe changed on another device since this change started.</summary>
    Changed,

    /// <summary>The recipe is not there any more, or is not the member's.</summary>
    Gone,
}
