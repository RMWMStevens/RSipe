namespace RSipe.Lib.Accounts;

/// <summary>Why a sign-in with a code failed.</summary>
public enum SignInFailureReason
{
    /// <summary>The code is not right; <see cref="SignInFailure.TriesLeft"/> says how many tries are left.</summary>
    WrongCode,

    /// <summary>No code works for the address any more: used, expired, or tried too often.</summary>
    NewCodeNeeded,
}
