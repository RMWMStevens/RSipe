namespace RSipe.Client.Services;

/// <summary>Whether the login is on, and who is signed in.</summary>
public enum AccountState
{
    /// <summary>Not known yet: nothing on the device, and no answer from the API yet.</summary>
    Unknown,

    /// <summary><c>Login:Enabled</c> is off on the server: <c>/api/v1/me</c> answered 404.</summary>
    Off,

    SignedOut,

    SignedIn,
}
