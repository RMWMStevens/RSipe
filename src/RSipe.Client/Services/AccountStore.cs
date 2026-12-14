using RSipe.Lib.Accounts;

namespace RSipe.Client.Services;

/// <summary>
/// Who is signed in, one per app: the copy kept on the device until the API answers, then the fresh
/// one. The header, the start screen and the account pages read it.
/// </summary>
/// <remarks>
/// The copy is plain text in <c>localStorage</c> (<c>rsipe.account</c>): <c>off</c>, <c>out</c>, or
/// <c>in</c>, the role and the name on three lines. So the first render can read it without JSON
/// (docs/fast-start.md, rules 3 and 6). The email address stays in memory only.
/// <para>
/// <see cref="SignedOutAsync"/> is the one place where the app forgets a member's data on the device,
/// so the next member on it sees nothing of the last one's: the recipe list (it holds drafts), the
/// editor's working copy, the step timers (they hold recipe names), the places kept by cooking mode
/// (they hold recipe ids), the search text and filters, the food rules (they can hold health data) and
/// the shopping list (it holds recipe ids) and the offline copies of recipes (they hold drafts).
/// </para>
/// </remarks>
public sealed class AccountStore(
    BrowserStorage storage, RecipeListStore recipeList, RecipeEditor editor, StepTimerService timers,
    CookingStore cooking, RecipeSearchState search, FindSearchState find, FoodRulesStore foodRules, ShoppingStore shopping,
    RecipeCopyStore copies)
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

    /// <summary>
    /// Forgets the member and the data on the device: after a sign-out, or when the API answers 401.
    /// <see cref="Changed"/> comes last, so the sign-in form shows after the device forgot.
    /// </summary>
    public async Task SignedOutAsync()
    {
        recipeList.MarkSignedOut();
        editor.Close();
        search.Forget();
        find.Forget();
        foodRules.Forget();
        cooking.Clear();
        shopping.Clear();
        await timers.ClearAsync();
        await copies.ClearAsync();

        Me = null;
        Name = null;
        Role = UserRole.Member;
        Set(AccountState.SignedOut, SignedOutText);
    }

    /// <summary>
    /// For a 401 on a page. When a member was signed in, the session ended: runs
    /// <see cref="SignedOutAsync"/> and returns true. Returns false, and changes nothing, when no
    /// member was signed in.
    /// </summary>
    public async Task<bool> SessionEndedAsync()
    {
        if (!IsSignedIn)
            return false;

        await SignedOutAsync();
        return true;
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
