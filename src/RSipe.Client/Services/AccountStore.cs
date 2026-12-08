using RSipe.Lib.Accounts;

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

/// <summary>
/// Who is signed in, one per app: the copy kept on the device until the API answers, then the fresh
/// one. The header, the start screen and the account pages read it.
/// </summary>
/// <remarks>
/// The copy is plain text in <c>localStorage</c> (<c>rsipe.account</c>): <c>off</c>, <c>out</c>, or
/// <c>in</c>, the role and the name on three lines. So the first render can read it without JSON
/// (docs/fast-start.md, rules 3 and 6). The email address stays in memory only.
/// </remarks>
public sealed class AccountStore(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.account";
    private const string OffText = "off";
    private const string SignedOutText = "out";
    private const string SignedInText = "in";

    private bool _read;

    /// <summary>Raised when <see cref="State"/> or the signed-in member changes.</summary>
    public event Action? Changed;

    public AccountState State { get; private set; }

    public bool IsSignedIn => State == AccountState.SignedIn;

    public bool IsOff => State == AccountState.Off;

    /// <summary>The signed-in member's name, from the device until the API answers.</summary>
    public string? Name { get; private set; }

    public UserRole Role { get; private set; }

    public bool IsAdmin => IsSignedIn && Role == UserRole.Admin;

    /// <summary>The fresh answer of <c>/api/v1/me</c> in this app session, with the email address.</summary>
    public Me? Me { get; private set; }

    /// <summary>Reads the copy kept on the device, once per app session.</summary>
    public void ReadCache()
    {
        if (_read)
            return;

        _read = true;
        var text = storage.Get(StorageKey);
        switch (text)
        {
            case OffText:
                State = AccountState.Off;
                break;
            case SignedOutText:
                State = AccountState.SignedOut;
                break;
            default:
                var lines = text?.Split('\n', 3);
                if (lines is [SignedInText, var role, var name] && Enum.TryParse<UserRole>(role, out var parsed))
                {
                    State = AccountState.SignedIn;
                    Role = parsed;
                    Name = name;
                }

                break;
        }
    }

    public void SignedIn(Me me)
    {
        Me = me;
        Name = me.Name;
        Role = me.Role;
        Set(AccountState.SignedIn, $"{SignedInText}\n{me.Role}\n{me.Name}");
    }

    /// <summary>Forgets the member: after a sign-out, or when the API answers 401.</summary>
    public void SignedOut()
    {
        Me = null;
        Name = null;
        Role = UserRole.Member;
        Set(AccountState.SignedOut, SignedOutText);
    }

    public void LoginOff()
    {
        Me = null;
        Name = null;
        Set(AccountState.Off, OffText);
    }

    private void Set(AccountState state, string text)
    {
        State = state;
        storage.Set(StorageKey, text);
        Changed?.Invoke();
    }
}
