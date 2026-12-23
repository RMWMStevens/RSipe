using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

/// <summary>
/// The member kept on the device in <c>rsipe.account</c>: role, member id and name. An older entry without the id still
/// reads (docs/features/accounts.md).
/// </summary>
public sealed class AccountStoreCacheTests
{
    private const string Key = "rsipe.account";

    private readonly FakeStorage _storage = new();

    [Fact]
    public async Task JoinRequests_FollowTheServerAndAnAnswer_ForTheAdminOnly()
    {
        var account = RecipeKit.Account(_storage);
        var changes = 0;
        account.Changed += () => changes++;
        var admin = new Me(12, "Ann", "ann@example.com", UserRole.Admin, JoinRequests: 3);

        account.SignedIn(admin);
        Assert.Equal(3, account.JoinRequests);

        changes = 0;
        account.SetJoinRequests(2);
        Assert.Equal((2, 1), (account.JoinRequests, changes));

        // A new answer of the server wins over the number the People page set.
        account.SignedIn(admin with { JoinRequests = 4 });
        Assert.Equal(4, account.JoinRequests);

        await account.SignedOutAsync();
        Assert.Equal(0, account.JoinRequests);

        account.SignedIn(new Me(7, "Bo", "bo@example.com", UserRole.Member, JoinRequests: 3));
        Assert.Equal(0, account.JoinRequests);
    }

    [Fact]
    public void SignedIn_KeepsTheRoleTheIdAndTheNameOnFourLines()
    {
        var account = RecipeKit.Account(_storage);

        account.SignedIn(new Me(12, "Ann", "ann@example.com", UserRole.Admin));

        Assert.Equal("in\nAdmin\n12\nAnn", _storage.Get(Key));
    }

    [Fact]
    public void ReadCache_TheNewEntry_KnowsTheMemberBeforeTheApiAnswers()
    {
        _storage.Set(Key, "in\nAdmin\n12\nAnn Lee");
        var account = RecipeKit.Account(_storage);

        account.ReadCache();

        Assert.True(account.IsSignedIn);
        Assert.Equal(UserRole.Admin, account.Role);
        Assert.Equal("Ann Lee", account.Name);
        Assert.Equal(12, account.MemberId);
        Assert.Null(account.Me);
    }

    [Fact]
    public void ReadCache_TheOlderThreeLineEntry_IsSignedInWithTheIdUnknown()
    {
        _storage.Set(Key, "in\nMember\nAnn Lee");
        var account = RecipeKit.Account(_storage);

        account.ReadCache();

        Assert.True(account.IsSignedIn);
        Assert.Equal(UserRole.Member, account.Role);
        Assert.Equal("Ann Lee", account.Name);
        Assert.Null(account.MemberId);
    }

    [Fact]
    public void ReadCache_ANameThatStartsWithANumber_IsNotTakenAsAnId()
    {
        _storage.Set(Key, "in\nMember\n3 Ann");
        var account = RecipeKit.Account(_storage);

        account.ReadCache();

        Assert.Equal("3 Ann", account.Name);
        Assert.Null(account.MemberId);
    }

    [Fact]
    public void ReadCache_AnOlderEntryThatIsRewrittenBySignedIn_ReadsAsTheNewForm()
    {
        _storage.Set(Key, "in\nMember\nAnn");
        var account = RecipeKit.Account(_storage);
        account.ReadCache();

        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        var again = RecipeKit.Account(_storage);
        again.ReadCache();
        Assert.Equal(7, again.MemberId);
        Assert.Equal("Ann", again.Name);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheIdAsWell()
    {
        var account = RecipeKit.Account(_storage);
        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.Equal(7, account.MemberId);

        await account.SignedOutAsync();

        Assert.Null(account.MemberId);
        var again = RecipeKit.Account(_storage);
        again.ReadCache();
        Assert.Null(again.MemberId);
        Assert.False(again.IsSignedIn);
    }

    [Fact]
    public void SignedIn_AnApiAnswerAfterADeviceId_MemberIdIsTheApiId()
    {
        _storage.Set(Key, "in\nMember\n3\nAnn");
        var account = RecipeKit.Account(_storage);
        account.ReadCache();

        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        Assert.Equal(7, account.MemberId);
    }
}
