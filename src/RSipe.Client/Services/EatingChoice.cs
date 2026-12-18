using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// Who's eating: the pick the member made on the start screen, kept on this device in <c>localStorage</c> as plain text
/// with the picked group's name, so the button shows it before any call. No pick means the default group. One per app.
/// It is a member's data: a sign-out forgets it (<see cref="AccountStore.SignedOutAsync"/>).
/// </summary>
public sealed class EatingChoice(
    BrowserStorage storage, FoodRulesStore foodRules, RecipeListStore list, RecipeSearchState search, FindSearchState find)
{
    private const string StorageKey = "rsipe.eating";

    private bool _read;
    private EatingPick? _pick;
    private string? _groupName;

    /// <summary>Raised when the pick changes.</summary>
    public event Action? Changed;

    /// <summary>The pick, or <see langword="null"/> for the default group.</summary>
    public EatingPick? Pick
    {
        get
        {
            Read();
            return _pick;
        }
    }

    /// <summary>The name of the group picked, or <see langword="null"/> when it is not known.</summary>
    public string? GroupName
    {
        get
        {
            Read();
            return _groupName;
        }
    }

    /// <summary>Grows with each <see cref="Set"/>: an answer asked for before it belongs to the old pick.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// The member picks who is eating. Everything that was checked against the old pick goes: the food rules in memory,
    /// the marks of the list and the search results, so nothing of it shows while the new answers are on their way, or
    /// when they never come.
    /// </summary>
    public void Set(EatingPick? pick, string? groupName = null)
    {
        Version++;
        Store(pick, groupName);
        list.DropMarks();
        search.Results = null;
        search.NextRequest();
        find.All = null;
        find.Results = null;
        find.NextRequest();
        foodRules.Forget();
        Changed?.Invoke();
    }

    /// <summary>
    /// Takes what is left of a pick the server does not know (<see cref="EatingPick.Fit"/>). Rules loaded for the old
    /// pick are marked old, so the next page loads them for the new one.
    /// </summary>
    public void Fit(EatingPick? pick)
    {
        Store(pick, null);

        // Not while a load runs: that load is the call being fitted, and its second try answers for the new pick.
        if (foodRules.Loaded)
        {
            foodRules.Invalidate();
        }

        Changed?.Invoke();
    }

    /// <summary>Forgets the pick: after a sign-out.</summary>
    public void Forget()
    {
        Version++;
        Store(null, null);
        Changed?.Invoke();
    }

    private void Read()
    {
        if (_read)
            return;

        _read = true;
        var lines = (storage.Get(StorageKey) ?? "").Split('\n', 2);
        if (EatingPick.TryParse(lines[0], out _pick) && _pick?.GroupId is not null && lines.Length > 1)
        {
            _groupName = lines[1];
        }
    }

    private void Store(EatingPick? pick, string? groupName)
    {
        _read = true;
        _pick = pick;
        _groupName = pick?.GroupId is null ? null : groupName;
        storage.Set(StorageKey, _groupName is null ? pick?.Value ?? "" : pick!.Value + "\n" + _groupName);
    }
}
