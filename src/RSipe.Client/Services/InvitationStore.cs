using System.Globalization;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// The group invitations that wait for the signed-in member: how many (the account button's badge, the account page's
/// Groups card, the start screen's line), and which (the line names the group of a single one). One per app, scoped like
/// the API classes it uses.
/// </summary>
/// <remarks>
/// The count comes with <c>/api/v1/me</c> (<see cref="Me.Invitations"/>), so a start asks nothing more
/// for it. The list is asked only while the count is above 0, after the first render
/// (docs/fast-start.md, rule 5). A fresh answer of <c>/api/v1/me</c> drops the list, and the Groups page sets it each
/// time it reads it (when it opens, and after Accept and Decline). A sign-out drops both.
/// Docs: docs/features/group-invitation-notices.md.
/// The device keeps the last count (<see cref="CountEntry"/>), so the start screen's line stands there before the account's
/// answer and the list does not move down when it comes.
/// </remarks>
public sealed class InvitationStore : IDisposable
{
    /// <summary>The name of the localStorage entry with the last known count.</summary>
    internal const string CountEntry = "rsipe.invitations";

    private readonly AccountStore _account;
    private readonly GroupApi _groups;
    private readonly BrowserStorage _storage;
    private GroupInvitation[]? _list;
    private Me? _seenMe;
    private bool _loading;
    private int _version;

    public InvitationStore(AccountStore account, GroupApi groups, BrowserStorage storage)
    {
        _account = account;
        _groups = groups;
        _storage = storage;
        _seenMe = account.Me;
        account.Changed += OnAccountChanged;
    }

    /// <summary>Raised when <see cref="Count"/>, <see cref="List"/> or <see cref="LoadFailed"/> changes.</summary>
    public event Action? Changed;

    /// <summary>The invitations, once the list is asked; null before, and while the count is 0.</summary>
    public GroupInvitation[]? List => _list;

    /// <summary>True when the last ask for the list failed. The count is still known from the account.</summary>
    public bool LoadFailed { get; private set; }

    /// <summary>
    /// The number of invitations: from the list when it is known, else from the account's answer, else the kept count.
    /// 0 when nobody is signed in.
    /// </summary>
    public int Count => !_account.IsSignedIn ? 0 : _list?.Length ?? _account.Me?.Invitations ?? KeptCount;

    private int KeptCount => int.TryParse(_storage.Get(CountEntry), out var count) ? count : 0;

    public void Dispose() => _account.Changed -= OnAccountChanged;

    /// <summary>
    /// Asks for the list when invitations wait and the list is not known. It never throws and sets <see cref="LoadFailed"/>
    /// when the answer does not come. A 401 ends the session like any page's call does.
    /// </summary>
    public async Task LoadAsync()
    {
        // A failed ask is not repeated until a fresh answer of the account: the line shows the count without the name.
        // The kept count alone asks nothing: the account's answer comes first.
        if (_loading || _list is not null || LoadFailed || _account.Me is null || Count == 0)
        {
            return;
        }

        _loading = true;
        var version = _version;
        try
        {
            var result = await _groups.InvitationsAsync();
            // Who is signed in, or the account's answer, changed while the call was on its way.
            if (version != _version)
            {
                // The render that follows asks again: it came while this call was still running.
                Changed?.Invoke();
                return;
            }

            if (result.Outcome == ApiOutcome.SignedOut)
            {
                await _account.SessionEndedAsync();
                return;
            }

            LoadFailed = result.Value is null;
            _list = result.Value;
            Changed?.Invoke();
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Sets the list, as the Groups page just read it.</summary>
    public void Set(GroupInvitation[] list)
    {
        _version++;
        _list = list;
        LoadFailed = false;
        Keep(list.Length);
        Changed?.Invoke();
    }

    private void OnAccountChanged()
    {
        // A sign-out, or a fresh answer of /api/v1/me: what was known may be old.
        if (!_account.IsSignedIn || !ReferenceEquals(_account.Me, _seenMe))
        {
            _seenMe = _account.Me;
            _version++;
            _list = null;
            LoadFailed = false;
            if (_account.Me is { } me)
            {
                Keep(me.Invitations);
            }
        }

        Changed?.Invoke();
    }

    private void Keep(int count)
    {
        if (count != KeptCount)
        {
            _storage.Set(CountEntry, count == 0 ? "" : count.ToString(CultureInfo.InvariantCulture));
        }
    }
}
