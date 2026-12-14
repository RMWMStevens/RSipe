using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Invites, leaving, and removing a member.
public sealed class PeopleTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Ans = "ans@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Invite_MailsTheInviteInItsLanguage_AndListsIt()
    {
        var response = await InviteAsync("Ans", Ans, MailLanguage.Nl);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var mail = await _app.Mail.WaitForAsync(Ans);
        Assert.Equal("Admin nodigt je uit voor RSipe", mail.Subject);
        Assert.Contains("Open http://localhost op je telefoon", mail.Body, StringComparison.Ordinal);
        Assert.Contains($"dit e-mailadres: {Ans}.", mail.Body, StringComparison.Ordinal);

        var people = await _admin.GetFromJsonAsync(AccountPaths.People, RSipeJsonContext.Default.PeopleList, Token);
        var invite = Assert.Single(people!.Invites);
        Assert.Equal(("Ans", Ans), (invite.Name, invite.Email));
        Assert.Equal(DateTimeKind.Utc, invite.CreatedAt.Kind);
        var stored = await _app.WithDatabaseAsync(database => database.Invites.SingleAsync(row => row.Id == invite.Id, Token));
        Assert.Equal(MailLanguage.Nl, stored.Language);
        Assert.Equal(["Admin", "Mia"], people.Members.Select(member => member.Name));
    }

    [Fact]
    public async Task Invite_AMembersAddress_Returns409()
    {
        var response = await InviteAsync("Mia again", "MIA@example.com", MailLanguage.En);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(_app.Mail.Sent, mail => mail.To == Mia);
    }

    [Fact]
    public async Task Invite_AnOpenInvitesAddress_Returns409()
    {
        await InviteAsync("Ans", Ans, MailLanguage.En);

        var again = await InviteAsync("Ans", Ans, MailLanguage.En);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Theory]
    [InlineData("", Ans)]
    [InlineData("Ans", "not-an-address")]
    public async Task Invite_Invalid_Returns400(string name, string email)
    {
        var response = await InviteAsync(name, email, MailLanguage.En);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SendAgain_MailsTheInviteAgain()
    {
        var invite = await ReadInviteAsync(await InviteAsync("Ans", Ans, MailLanguage.En));

        var response = await _admin.PostAsync(AccountPaths.SendInvite(invite.Id), content: null, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await _app.Mail.WaitForAsync(Ans, count: 2);
    }

    [Fact]
    public async Task Invite_MailFails_Returns503_AndKeepsTheInvite()
    {
        _app.Mail.Fail = true;

        var response = await InviteAsync("Ans", Ans, MailLanguage.En);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var stored = await _app.WithDatabaseAsync(database => database.Invites.SingleAsync(Token));
        Assert.Null(stored.LastSentAt);
    }

    [Fact]
    public async Task Withdraw_DeletesTheInvite_SoItsAddressGetsNoCode()
    {
        var invite = await ReadInviteAsync(await InviteAsync("Ans", Ans, MailLanguage.En));

        var response = await _admin.DeleteAsync(AccountPaths.Invite(invite.Id), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await _app.WithDatabaseAsync(database => database.Invites.ToListAsync(Token)));
        await _app.NewClient().AskCodeAsync(Ans);
        await _app.NewClient().AskCodeAsync(Mia);
        await _app.Mail.WaitForAsync(Mia);
        Assert.Single(_app.Mail.Sent, mail => mail.To == Ans);
    }

    [Fact]
    public async Task Leave_ClearsTheAccount_KeepsPublishedRecipes_DeletesDrafts()
    {
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        var published = await CreateRecipeAsync(mia, "Pancakes");
        Assert.Equal(HttpStatusCode.OK, (await mia.PostAsync(RecipePaths.Publish(published.Id), content: null, Token)).StatusCode);
        var draft = await CreateRecipeAsync(mia, "Soup draft");
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        await mia.AskCodeAsync(Mia);
        await _app.Mail.WaitForAsync(Mia, count: 2);

        var miaId = (await mia.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token))!.Id;

        var response = await mia.DeleteAsync(AccountPaths.Me, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await mia.GetAsync(AccountPaths.Me, Token)).StatusCode);
        var user = await _app.WithDatabaseAsync(database => database.Users.SingleAsync(row => row.Id == miaId, Token));
        Assert.Equal(("", null), (user.DisplayName, user.Email));
        Assert.NotNull(user.LeftAt);
        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.Sessions.Where(row => row.UserId == user.Id).ToListAsync(Token));
            var miaHash = Secrets.EmailHash(Mia);
            Assert.Empty(await database.SignInCodes.Where(row => row.EmailHash == miaHash).ToListAsync(Token));
            Assert.Null(await database.Recipes.FirstOrDefaultAsync(row => row.Id == draft.Id, Token));
            Assert.Empty(await database.Set<Step>().Where(step => step.RecipeId == draft.Id).ToListAsync(Token));
            return 0;
        });
        var list = await _admin.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token);
        var kept = Assert.Single(list!);
        Assert.Equal(("Pancakes", null), (kept.Name, kept.AuthorName));
        Assert.DoesNotContain((await _admin.GetFromJsonAsync(AccountPaths.People, RSipeJsonContext.Default.PeopleList, Token))!.Members, member => member.Id == user.Id);
    }

    [Fact]
    public async Task Remove_AMember_WorksLikeLeaving()
    {
        var miaToken = await _app.SignInAsync(Mia);
        var miaId = (await _app.ClientWithSession(miaToken).GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token))!.Id;

        var response = await _admin.DeleteAsync(AccountPaths.Member(miaId), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.ClientWithSession(miaToken).GetAsync(AccountPaths.Me, Token)).StatusCode);
        var user = await _app.WithDatabaseAsync(database => database.Users.SingleAsync(row => row.Id == miaId, Token));
        Assert.Equal(("", null), (user.DisplayName, user.Email));
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(AccountPaths.Member(miaId), Token)).StatusCode);
    }

    // The invite holds the name and address too, so it goes with the account.
    [Fact]
    public async Task Leave_DeletesTheInviteTheMemberJoinedWith()
    {
        await InviteAsync("Ans", Ans, MailLanguage.En);
        var ans = _app.ClientWithSession(await _app.SignInAsync(Ans, mailNumber: 2));
        Assert.Single(await _app.WithDatabaseAsync(database => database.Invites.Where(invite => invite.UserId != null).ToListAsync(Token)));

        await ans.DeleteAsync(AccountPaths.Me, Token);

        Assert.Empty(await _app.WithDatabaseAsync(database => database.Invites.ToListAsync(Token)));
    }

    [Fact]
    public async Task Remove_Themselves_Returns400()
    {
        var me = await _admin.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token);

        var response = await _admin.DeleteAsync(AccountPaths.Member(me!.Id), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Task<HttpResponseMessage> InviteAsync(string name, string email, MailLanguage language) =>
        _admin.PostAsync(AccountPaths.Invites, JsonContent.Create(new InviteRequest(name, email, language), RSipeJsonContext.Default.InviteRequest), Token);

    private static async Task<InviteSummary> ReadInviteAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.InviteSummary, Token))!;

    private static async Task<RecipeDetails> CreateRecipeAsync(HttpClient client, string name)
    {
        var save = new RecipeSave(name, null, RecipeTypes.Dinner, 2, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 0,
            [new RecipeIngredientSave(null, Unit.None, null, "salt", "en", null, "to taste", false)],
            [new RecipeStep("Mix the salt.", null, false)]);
        var response = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }
}
