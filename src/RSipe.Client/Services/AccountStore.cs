using RSipe.Lib.Accounts;

namespace RSipe.Client.Services;

/// <summary>
/// Who is signed in, one per app: the copy kept on the device until the API answers, then the fresh
/// one. The header, the start screen and the account pages read it.
/// </summary>
/// <remarks>
/// The copy is plain text in <c>localStorage</c> (<c>rsipe.account</c>): <c>off</c>, <c>out</c> (signed out, the offline
/// copies cleared cleanly), <c>out-uncleared</c> (signed out, a clear failed), or
/// <c>in</c>, the role, the member id and the name on four lines (an older copy has no id line: it reads as signed in, with the id
/// unknown until <c>/api/v1/me</c> answers). So the first render can read it without JSON
/// (docs/fast-start.md, rules 3 and 6). The email address stays in memory only.
/// <para>
/// <see cref="SignedOutAsync"/> is the one place where the app forgets a member's data on the device
/// (<see cref="LoginOffAsync"/> runs the same code for a member who was signed in),
/// so the next member on it sees nothing of the last one's: the recipe list (it holds drafts), the
/// editor's working copy, the step timers (they hold recipe names), the places kept by cooking mode
/// (they hold recipe ids), the search text and filters, the food rules (they can hold health data), who's eating (a
/// group's name or member ids) and the shopping list (it holds recipe ids), the short message (it can name a recipe or a
/// person, and its Undo would put a recipe back), the recipes kept in memory for this session,
/// the offline copies of recipes (they hold drafts), the unsent recipes and the kept ingredient list, the kept At home list (it holds what a member has at home), and the freezer reminder's time and the switches of the notices (the
/// server drops the subscription with the session; see docs/features/freezer-reminders.md). A session that ends by itself
/// keeps the unsent recipes and photos, hidden, for that member (<see cref="DeviceRecipeStore.SetAside"/>).
/// </para>
/// <para>
/// Both changes of member write this copy before they touch anything else: another open tab reads it before each write
/// and reloads instead (js/app.js), so it can't put the last member's typing back. A session that ends also closes the
/// app's notifications (<see cref="BrowserNotifications"/>).
/// </para>
/// </remarks>
public sealed class AccountStore(
    BrowserStorage storage, RecipeListStore recipeList, RecipeEditor editor, StepTimerService timers,
    CookingStore cooking, RecipeSearchState search, FindSearchState find, FoodRulesStore foodRules, GuestRulesStore guestRules, ShoppingStore shopping,
    RecipeCopyStore copies, RecipeMemory memory, EatingChoice eating, DeviceRecipeStore device, KeptIngredients ingredients, KeptAtHome atHome, PendingPhotoStore photos,
    BrowserNotifications notifications, ShortMessages messages)
{
    private const string StorageKey = "rsipe.account";
    private const string OffText = "off";
    private const string SignedOutText = "out";
    private const string SignedOutUnclearedText = "out-uncleared";
    private const string SignedInText = "in";
    // js/push.js keeps the freezer reminder's time here, and whether the invitation and join request notices are on; empty is off.
    private const string ReminderEntry = "rsipe.reminder"; // secret-ok: the name of a localStorage entry
    private const string InvitesEntry = "rsipe.invites"; // secret-ok: the name of a localStorage entry
    private const string RequestsEntry = "rsipe.requests"; // secret-ok: the name of a localStorage entry

    private bool _read;

    // How many requests to join wait, as the People page last saw them. Null until it did: then Me has the number.
    private int? _joinRequests;

    // True when the offline copies are known to be clear: the device says "out" (stored only after a clean clear), or this
    // session's clear was clean. A new sign-in resets it.
    private bool _copiesCleared;

    // The member id kept on the device, for the pages that ask "is this me" before /api/v1/me has answered.
    private int? _cachedId;

    /// <summary>Raised when <see cref="State"/> or the signed-in member changes.</summary>
    public event Action? Changed;

    public AccountState State { get; private set; }

    public bool IsSignedIn => State == AccountState.SignedIn;

    public bool IsOff => State == AccountState.Off;

    /// <summary>The signed-in member's name, from the device until the API answers.</summary>
    public string? Name { get; private set; }

    public UserRole Role { get; private set; }

    /// <summary>
    /// The signed-in member's id: from <see cref="Me"/> once the API answered, else from the copy on the device, else null
    /// (an older copy, or <c>/api/v1/me</c> has not answered). A page that offers an action on a person asks this, and offers
    /// none while it is null.
    /// </summary>
    public int? MemberId => Me?.Id ?? _cachedId;

    /// <summary>
    /// Counts each change of who is signed in (a sign-in, a sign-out, the login switched off). A call that started before a
    /// change drops its answer when the count has moved (<see cref="AccountRefresh"/>).
    /// </summary>
    public int Version { get; private set; }

    public bool IsAdmin => IsSignedIn && Role == UserRole.Admin;

    /// <summary>The fresh answer of <c>/api/v1/me</c> in this app session, with the email address.</summary>
    public Me? Me { get; private set; }

    /// <summary>The requests to join that wait, for the admin; 0 for everyone else.</summary>
    public int JoinRequests => IsAdmin ? _joinRequests ?? Me?.JoinRequests ?? 0 : 0;

    /// <summary>
    /// Takes over the number the People page loaded, so the badge follows an answer at once. <see cref="Me"/> stays the
    /// same object: a new one would make <see cref="InvitationStore"/> read its list again.
    /// </summary>
    public void SetJoinRequests(int count)
    {
        if (count == JoinRequests)
            return;

        _joinRequests = count;
        Changed?.Invoke();
    }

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
                _copiesCleared = true;
                break;
            case SignedOutUnclearedText:
                State = AccountState.SignedOut;
                break;
            default:
                // A name has no control character (SignInRules.IsValidName), so it is always the last line.
                var lines = text?.Split('\n', 4);
                if (lines is [SignedInText, var role, .., var name] && Enum.TryParse<UserRole>(role, out var parsed))
                {
                    State = AccountState.SignedIn;
                    Role = parsed;
                    Name = name;
                    if (lines is [_, _, var id, _] && int.TryParse(id, out var memberId))
                    {
                        _cachedId = memberId;
                    }
                }

                break;
        }
    }

    public void SignedIn(Me me)
    {
        var copy = $"{SignedInText}\n{me.Role}\n{me.Id}\n{me.Name}";
        // Another member without a sign-out in between, such as after a sign-in link: the unsent work was not theirs, and the
        // recipes kept in memory and on the device hold their personal notes.
        if (MemberId is { } last && last != me.Id)
        {
            storage.Set(StorageKey, copy);
            notifications.CloseAll();
            messages.Clear();
            device.Clear();
            ingredients.Clear();
            atHome.Clear();
            memory.Clear();
            // Not awaited: the copies refuse a write from before this call at once (RecipeCopyStore.Epoch).
            _ = copies.ClearAsync();
        }

        device.TakeBack(me.Id);
        // Not awaited: a kept photo names its member, so one that is not deleted yet is neither shown nor sent.
        _ = photos.KeepOnlyAsync(me.Id);
        _copiesCleared = false;
        _joinRequests = null;
        Me = me;
        Name = me.Name;
        Role = me.Role;
        Set(AccountState.SignedIn, copy);
    }

    /// <summary>
    /// Forgets the member and the data on the device: after a sign-out, or when the API answers 401.
    /// <see cref="Changed"/> comes last, so the sign-in form shows after the device forgot.
    /// </summary>
    /// <param name="keepUnsent">
    /// True when the session ended by itself: the member did not choose to lose their unsent recipes, so those are set aside
    /// for when they sign in again.
    /// </param>
    public async Task SignedOutAsync(bool keepUnsent = false)
    {
        await ForgetAsync(keepUnsent);

        Me = null;
        _cachedId = null;
        Name = null;
        Role = UserRole.Member;
        Set(AccountState.SignedOut, _copiesCleared ? SignedOutText : SignedOutUnclearedText);
    }

    // The offline copies are cleared unless the device kept "signed out" after a clean clear: nothing writes copies while
    // signed out, so a start in that state needs no clear, and loads no module and opens no database for it.
    private async Task ForgetAsync(bool keepUnsent)
    {
        if (IsSignedIn)
        {
            // Before anything is cleared, so another tab stops writing. A start that finds this finishes the clear.
            storage.Set(StorageKey, SignedOutUnclearedText);
            notifications.CloseAll();
        }

        recipeList.MarkSignedOut();
        editor.Close();
        search.Forget();
        find.Forget();
        foodRules.Forget();
        guestRules.Forget();
        eating.Forget();
        cooking.Clear();
        // Before the list: a press on Undo after this would put a recipe back on the cleared list.
        messages.Clear();
        shopping.Clear();
        memory.Clear();
        if (!keepUnsent)
        {
            device.Clear();
        }
        else if (MemberId is { } member)
        {
            device.SetAside(member);
        }
        else if (IsSignedIn)
        {
            // An older copy without the member's id: nobody can tell whose work it is.
            device.Clear();
        }

        ingredients.Clear();
        atHome.Clear();
        if (!keepUnsent)
        {
            await photos.ClearAsync();
        }

        // So the next member on this device does not renew the last one's reminder and notices as their own.
        storage.Set(ReminderEntry, "");
        storage.Set(InvitesEntry, "");
        storage.Set(RequestsEntry, "");
        _joinRequests = null;
        storage.Set(InvitationStore.CountEntry, "");
        await timers.ClearAsync();
        if (!_copiesCleared)
        {
            await copies.ClearAsync();
            _copiesCleared = !copies.IsBroken && !copies.PhotosBroken;
        }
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

        await SignedOutAsync(keepUnsent: true);
        return true;
    }

    /// <summary>
    /// For a 404 on <c>/api/v1/me</c>: the login is off on the server. A member who was signed in on this device is forgotten
    /// as <see cref="SignedOutAsync"/> does, but their unsent work stays, as the member did not choose to lose it; from any
    /// other state nothing is left to forget.
    /// </summary>
    public async Task LoginOffAsync()
    {
        if (IsSignedIn)
        {
            await ForgetAsync(keepUnsent: true);
            Role = UserRole.Member;
        }

        Me = null;
        _cachedId = null;
        Name = null;
        Set(AccountState.Off, OffText);
    }

    private void Set(AccountState state, string text)
    {
        Version++;
        State = state;
        storage.Set(StorageKey, text);
        Changed?.Invoke();
    }
}
