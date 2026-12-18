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
    public void SignedIn_KeepsTheRoleTheIdAndTheNameOnFourLines()
    {
        var account = AccountRefreshTests.Account(_storage);

        account.SignedIn(new Me(12, "Ann", "ann@example.com", UserRole.Admin));

        Assert.Equal("in\nAdmin\n12\nAnn", _storage.Get(Key));
    }

    [Fact]
    public void ReadCache_TheNewEntry_KnowsTheMemberBeforeTheApiAnswers()
    {
        _storage.Set(Key, "in\nAdmin\n12\nAnn Lee");
        var account = AccountRefreshTests.Account(_storage);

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
        var account = AccountRefreshTests.Account(_storage);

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
        var account = AccountRefreshTests.Account(_storage);

        account.ReadCache();

        Assert.Equal("3 Ann", account.Name);
        Assert.Null(account.MemberId);
    }

    [Fact]
    public void ReadCache_AnOlderEntryThatIsRewrittenBySignedIn_ReadsAsTheNewForm()
    {
        _storage.Set(Key, "in\nMember\nAnn");
        var account = AccountRefreshTests.Account(_storage);
        account.ReadCache();

        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        var again = AccountRefreshTests.Account(_storage);
        again.ReadCache();
        Assert.Equal(7, again.MemberId);
        Assert.Equal("Ann", again.Name);
    }

    [Fact]
    public async Task SignedOutAsync_ForgetsTheIdAsWell()
    {
        var account = AccountRefreshTests.Account(_storage);
        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.Equal(7, account.MemberId);

        await account.SignedOutAsync();

        Assert.Null(account.MemberId);
        var again = AccountRefreshTests.Account(_storage);
        again.ReadCache();
        Assert.Null(again.MemberId);
        Assert.False(again.IsSignedIn);
    }

    [Fact]
    public void MemberId_TheApiAnswerWinsOverTheDevice()
    {
        _storage.Set(Key, "in\nMember\n3\nAnn");
        var account = AccountRefreshTests.Account(_storage);
        account.ReadCache();

        account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));

        Assert.Equal(7, account.MemberId);
    }
}
