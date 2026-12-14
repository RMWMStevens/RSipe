using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Who counts in a group: only a member who accepted it, and only rules a member shares. Synthetic data, all through the API.
// A (Mia) makes "Home" with an extra rule for pork mince and adds B (Bas), C (Cleo) and D (Dirk); B and D accept, C does not.
// B is vegetarian and avoids peanuts. C avoids milk. D avoids gluten and does not share. E (Eli) is in no group.
// Recipes: B has one with peanuts, C one with milk, D one with bread, E one with mince.
public sealed class GroupConsentTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";
    private const string Eli = "eli@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _a = null!;
    private HttpClient _b = null!;
    private HttpClient _c = null!;
    private HttpClient _d = null!;
    private HttpClient _e = null!;
    private int _bId;
    private int _cId;
    private int _dId;
    private int _eId;
    private int _home;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _bId = await _app.AddMemberAsync("Bas", Bas);
        _cId = await _app.AddMemberAsync("Cleo", Cleo);
        _dId = await _app.AddMemberAsync("Dirk", Dirk);
        _eId = await _app.AddMemberAsync("Eli", Eli);
        _a = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _b = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _c = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _d = _app.ClientWithSession(await _app.SignInAsync(Dirk));
        _e = _app.ClientWithSession(await _app.SignInAsync(Eli));

        await _app.LabelAsync("gehakt", DietLevel.Meat, Allergens.None);
        await _app.LabelAsync("champignons", DietLevel.Vegan, Allergens.Peanuts);
        await _app.LabelAsync("melk", DietLevel.Vegetarian, Allergens.Milk);
        await _app.LabelAsync("brood", DietLevel.Vegan, Allergens.Gluten);
        await _app.LabelAsync("rijst", DietLevel.Vegan, Allergens.None);
        await _app.AddRecipeAsync(_bId, "B peanut", "champignons", "rijst");
        await _app.AddRecipeAsync(_cId, "C milk", "melk", "rijst");
        await _app.AddRecipeAsync(_dId, "D bread", "brood", "rijst");
        await _app.AddRecipeAsync(_eId, "E pork", "gehakt", "rijst");

        await _b.SetRulesAsync(DietLevel.Vegetarian, Allergens.Peanuts);
        await _c.SetRulesAsync(allergens: Allergens.Milk);
        Assert.Equal(HttpStatusCode.OK, (await _d.PutRulesAsync(new FoodRulesSave(null, Allergens.Gluten, [], [], ShareWithGroups: false))).StatusCode);

        var created = await _a.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token);
        _home = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        var mince = await _app.IngredientIdAsync("gehakt");
        Assert.Equal(HttpStatusCode.OK, (await _a.PutAsJsonAsync(GroupPaths.FoodRules(_home), new GroupFoodRulesSave(null, Allergens.None, [mince]), RSipeJsonContext.Default.GroupFoodRulesSave, Token)).StatusCode);
        await GroupKit.JoinAsync(_a, _b, _home, _bId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_a, _home, _cId, Token)).StatusCode);
        await GroupKit.JoinAsync(_a, _d, _home, _dId, Token);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static async Task<CheckedFoodRules> CheckedOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(FoodRulePaths.CheckedFoodRules, RSipeJsonContext.Default.CheckedFoodRules, Token))!;

    private static async Task<GroupInvitation[]> InvitationsOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(GroupPaths.Invitations, RSipeJsonContext.Default.GroupInvitationArray, Token))!;

    private static async Task<string[]> NamesAsync(HttpClient client, string query) =>
        [.. (await client.ListAsync(query)).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    private static async Task<string[]> MarkedAsync(HttpClient client) =>
        [.. (await client.ListAsync()).Where(recipe => recipe.BreaksRules).Select(recipe => recipe.Name).Order(StringComparer.Ordinal)];

    private static async Task<string[]> CooksAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync(RecipePaths.Cooks, RSipeJsonContext.Default.CookArray, Token))!.Select(cook => cook.Name).Order(StringComparer.Ordinal)];

    private static async Task<int> CreateAsync(HttpClient client, string name) =>
        (await (await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;

    private static async Task<int?> DefaultOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(GroupPaths.Default, RSipeJsonContext.Default.DefaultGroup, Token))!.GroupId;

    [Fact]
    public async Task Invited_IsNotAGroupmate_ForHomeFindAndTheCooks()
    {
        // A, B and D share Home; C is invited and counts for nothing, so C's recipe is in Find.
        var home = await NamesAsync(_a, "?by=home");
        Assert.Contains("B peanut", home);
        Assert.Contains("D bread", home);
        Assert.DoesNotContain("C milk", home);
        Assert.Contains("C milk", await NamesAsync(_a, "?by=others"));
        Assert.Equal(["Cleo", "Eli"], await CooksAsync(_a));
        // The other way round: C sees no recipe of Home's members on the start screen.
        Assert.DoesNotContain("B peanut", await NamesAsync(_c, "?by=home"));
        Assert.Contains("B peanut", await NamesAsync(_c, "?by=others"));
    }

    [Fact]
    public async Task Invited_CannotReadOrChangeTheGroup_AndItIsNotOnTheirList()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(GroupPaths.Group(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PutAsJsonAsync(GroupPaths.Group(_home), new GroupRequest("Mine"), RSipeJsonContext.Default.GroupRequest, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(GroupPaths.FoodRules(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PutAsJsonAsync(GroupPaths.FoodRules(_home), new GroupFoodRulesSave(null, Allergens.None, []), RSipeJsonContext.Default.GroupFoodRulesSave, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(GroupPaths.PeopleFoodRules(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GroupKit.InviteAsync(_c, _home, _eId, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync(GroupPaths.Member(_home, _bId), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync(GroupPaths.Group(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PutAsJsonAsync(GroupPaths.Default, new DefaultGroup(_home), RSipeJsonContext.Default.DefaultGroup, Token)).StatusCode);
        Assert.Empty((await _c.GetFromJsonAsync(GroupPaths.Groups, RSipeJsonContext.Default.GroupSummaryArray, Token))!);
        Assert.Null(await DefaultOfAsync(_c));
        // The members still see the group as it was.
        Assert.Equal("Home", (await _a.GetFromJsonAsync(GroupPaths.Group(_home), RSipeJsonContext.Default.GroupSummary, Token))!.Name);
    }

    [Fact]
    public async Task Invitations_ShowTheGroupNameAndTheAcceptedNamesOnly()
    {
        var response = await _c.GetAsync(GroupPaths.Invitations, Token);
        var invitations = await InvitationsOfAsync(_c);

        var invitation = Assert.Single(invitations);
        Assert.Equal(_home, invitation.GroupId);
        Assert.Equal("Home", invitation.Name);
        Assert.Equal(["Bas", "Dirk", "Mia"], invitation.AcceptedNames);
        // No rule, and no invited person: not C's own name either.
        var json = await response.Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("diet", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("allerg", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Cleo", json, StringComparison.Ordinal);
        Assert.Empty(await InvitationsOfAsync(_a));
        Assert.Empty(await InvitationsOfAsync(_b));
    }

    [Fact]
    public async Task Checks_OfAMember_HoldOnlyAcceptedSharingPeople_AndNameTheGaps()
    {
        var part = (await CheckedOfAsync(_a)).Group!;

        Assert.Equal(["Bas"], part.People.Select(person => person.Name));
        Assert.Equal(["Cleo"], part.Invited);
        Assert.Equal(["Dirk"], part.NotSharing);
        Assert.Equal(DietLevel.Vegetarian, part.People[0].Diet);
        Assert.Equal(Allergens.Peanuts, part.People[0].AvoidAllergens);
        Assert.Equal(["gehakt"], part.Extra.AvoidIngredients.Select(ingredient => ingredient.NameNl));
        // C's milk and D's gluten are in no field: not in the merge, a person or the extra rules.
        Assert.Equal(Allergens.Peanuts, part.AvoidAllergens);
        Assert.All(part.People, person => Assert.Equal(Allergens.None, person.AvoidAllergens & (Allergens.Milk | Allergens.Gluten)));
        Assert.Equal(Allergens.None, part.Extra.AvoidAllergens);
        var json = await (await _a.GetAsync(FoodRulePaths.CheckedFoodRules, Token)).Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("\"userId\":" + _cId, json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"userId\":" + _dId, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_MarksByAcceptedSharingPeopleOnly()
    {
        // B's peanuts and diet, and Home's mince: B's recipe and E's pork. Not C's milk and not D's bread.
        Assert.Equal(["B peanut", "E pork"], await MarkedAsync(_a));
        Assert.Equal(["C milk", "D bread"], await NamesAsync(_a, "?fits=1"));
    }

    [Fact]
    public async Task Accept_MakesAFullMember_WhoseRulesCount_AndTheirDefaultIsTheGroup()
    {
        var accepted = await _c.PostAsync(GroupPaths.Accept(_home), content: null, Token);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(["Bas", "Cleo", "Dirk", "Mia"], (await accepted.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Members.Select(member => member.Name));
        Assert.Equal(_home, await DefaultOfAsync(_c));
        Assert.Empty(await InvitationsOfAsync(_c));
        var part = (await CheckedOfAsync(_a)).Group!;
        Assert.Equal(["Bas", "Cleo"], part.People.Select(person => person.Name));
        Assert.Empty(part.Invited);
        Assert.Equal(Allergens.Peanuts | Allergens.Milk, part.AvoidAllergens);
        Assert.Contains("C milk", await MarkedAsync(_a));
        // C is a groupmate now, and accepting twice is fine.
        Assert.Contains("C milk", await NamesAsync(_a, "?by=home"));
        Assert.Equal(HttpStatusCode.OK, (await _c.PostAsync(GroupPaths.Accept(_home), content: null, Token)).StatusCode);
    }

    [Fact]
    public async Task Accept_KeepsADefaultGroupTheMemberHas()
    {
        var own = await CreateAsync(_c, "Mine");

        await GroupKit.AcceptAsync(_c, _home, Token);

        Assert.Equal(own, await DefaultOfAsync(_c));
    }

    [Fact]
    public async Task Accept_ByAMemberWhoAcceptedAlready_KeepsTheirChoiceOfOnlyMyRules()
    {
        await GroupKit.AcceptAsync(_c, _home, Token);
        Assert.Equal(HttpStatusCode.OK, (await _c.PutAsJsonAsync(GroupPaths.Default, new DefaultGroup(null), RSipeJsonContext.Default.DefaultGroup, Token)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _c.PostAsync(GroupPaths.Accept(_home), content: null, Token)).StatusCode);

        Assert.Null(await DefaultOfAsync(_c));
    }

    [Fact]
    public async Task RemovingAPerson_LeavesAGroupWithNoAcceptedMemberElsewhereAlone()
    {
        // A group no action touched, with only an invited row: a sweep over all groups would delete it.
        var untouched = await _app.WithDatabaseAsync(async database =>
        {
            var group = new Group { Name = "Untouched", CreatedAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc) };
            database.Groups.Add(group);
            await database.SaveChangesAsync(Token);
            database.GroupMembers.Add(new GroupMember { GroupId = group.Id, UserId = _eId, AddedAt = group.CreatedAt });
            await database.SaveChangesAsync(Token);
            return group.Id;
        });

        Assert.Equal(HttpStatusCode.NoContent, (await _a.DeleteAsync(GroupPaths.Member(_home, _cId), Token)).StatusCode);

        Assert.True(await _app.WithDatabaseAsync(database => database.Groups.AnyAsync(group => group.Id == untouched, Token)));
    }

    [Fact]
    public async Task LeavingTheApp_DeletesOnlyTheGroupsLeftWithoutAcceptedMember()
    {
        var untouched = await _app.WithDatabaseAsync(async database =>
        {
            var group = new Group { Name = "Untouched", CreatedAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc) };
            database.Groups.Add(group);
            await database.SaveChangesAsync(Token);
            database.GroupMembers.Add(new GroupMember { GroupId = group.Id, UserId = _eId, AddedAt = group.CreatedAt });
            await database.SaveChangesAsync(Token);
            return group.Id;
        });
        var onlyBas = await CreateAsync(_b, "Only Bas");

        Assert.Equal(HttpStatusCode.NoContent, (await _b.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.True(await _app.WithDatabaseAsync(database => database.Groups.AnyAsync(group => group.Id == untouched, Token)));
        Assert.False(await _app.WithDatabaseAsync(database => database.Groups.AnyAsync(group => group.Id == onlyBas, Token)));
        Assert.True(await _app.WithDatabaseAsync(database => database.Groups.AnyAsync(group => group.Id == _home, Token)));
    }

    [Fact]
    public async Task Accept_ByANonInvitedMember_Returns404_AndLeavesTheGroupAsItWas()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _e.PostAsync(GroupPaths.Accept(_home), content: null, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _e.PostAsync(GroupPaths.Accept(_home + 100), content: null, Token)).StatusCode);
        Assert.Empty((await _e.GetFromJsonAsync(GroupPaths.Groups, RSipeJsonContext.Default.GroupSummaryArray, Token))!);
        Assert.Equal(4, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(row => row.GroupId == _home, Token)));
    }

    [Fact]
    public async Task Decline_RemovesTheInvite_AndTheMembersSeeNoGap()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(GroupPaths.Mine(_home), Token)).StatusCode);

        Assert.Empty(await InvitationsOfAsync(_c));
        Assert.Empty((await CheckedOfAsync(_a)).Group!.Invited);
        Assert.Equal(["Bas", "Dirk", "Mia"], (await _a.GetFromJsonAsync(GroupPaths.Group(_home), RSipeJsonContext.Default.GroupSummary, Token))!.Members.Select(member => member.Name));
        // A second decline, and a decline by someone who was never invited: the same answer as for every group call.
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync(GroupPaths.Mine(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _e.DeleteAsync(GroupPaths.Mine(_home), Token)).StatusCode);
    }

    [Fact]
    public async Task TakeBack_ByAMember_RemovesTheInvite()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _a.DeleteAsync(GroupPaths.Member(_home, _cId), Token)).StatusCode);

        Assert.Empty(await InvitationsOfAsync(_c));
        Assert.Empty((await CheckedOfAsync(_a)).Group!.Invited);
    }

    [Fact]
    public async Task GroupWithNoAcceptedMember_GoesWithItsInvites()
    {
        var alone = await CreateAsync(_a, "Alone");
        await GroupKit.InviteAsync(_a, alone, _eId, Token);
        Assert.Single(await InvitationsOfAsync(_e));

        Assert.Equal(HttpStatusCode.NoContent, (await _a.DeleteAsync(GroupPaths.Mine(alone), Token)).StatusCode);

        Assert.Empty(await InvitationsOfAsync(_e));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(row => row.GroupId == alone, Token)));
        Assert.False(await _app.WithDatabaseAsync(database => database.Groups.AnyAsync(group => group.Id == alone, Token)));
    }

    [Fact]
    public async Task LeavingTheApp_DeletesTheInvites()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(row => row.UserId == _cId, Token)));
        Assert.Empty((await CheckedOfAsync(_a)).Group!.Invited);
    }

    [Fact]
    public async Task SharingSwitch_DefaultsOn_IsSavedByTheRulesSave_AndANullKeepsIt()
    {
        Assert.True((await _e.GetRulesAsync()).ShareWithGroups);
        Assert.True((await _b.GetRulesAsync()).ShareWithGroups);
        Assert.False((await _d.GetRulesAsync()).ShareWithGroups);

        // B switches off: B leaves the people and is named as not sharing.
        Assert.Equal(HttpStatusCode.OK, (await _b.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Peanuts, [], [], ShareWithGroups: false))).StatusCode);
        var part = (await CheckedOfAsync(_a)).Group!;
        Assert.Empty(part.People);
        Assert.Equal(["Bas", "Dirk"], part.NotSharing);
        Assert.Equal(Allergens.None, part.AvoidAllergens);
        Assert.Equal(["E pork"], await MarkedAsync(_a));

        // An older client that sends no choice keeps it off.
        Assert.Equal(HttpStatusCode.OK, (await _b.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Peanuts, [], []))).StatusCode);
        Assert.False((await _b.GetRulesAsync()).ShareWithGroups);

        // B's own checks use B's rules all the same.
        Assert.Equal(Allergens.Peanuts, (await CheckedOfAsync(_b)).Mine.AvoidAllergens);

        Assert.Equal(HttpStatusCode.OK, (await _b.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Peanuts, [], [], ShareWithGroups: true))).StatusCode);
        Assert.Equal(["Bas"], (await CheckedOfAsync(_a)).Group!.People.Select(person => person.Name));
    }

    [Fact]
    public async Task PeopleFoodRules_OfTheGroupPage_AreTheSameAsTheChecks_ForAMemberOnly()
    {
        var part = (await _a.GetFromJsonAsync(GroupPaths.PeopleFoodRules(_home), RSipeJsonContext.Default.GroupFoodRulePart, Token))!;

        Assert.Equal(["Bas"], part.People.Select(person => person.Name));
        Assert.Equal(["Cleo"], part.Invited);
        Assert.Equal(["Dirk"], part.NotSharing);
        // A member sees the rules of the others, and not their own.
        var asB = (await _b.GetFromJsonAsync(GroupPaths.PeopleFoodRules(_home), RSipeJsonContext.Default.GroupFoodRulePart, Token))!;
        Assert.DoesNotContain(asB.People, person => person.Name == "Bas");
        Assert.Equal(HttpStatusCode.NotFound, (await _e.GetAsync(GroupPaths.PeopleFoodRules(_home), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _a.GetAsync(GroupPaths.PeopleFoodRules(_home + 100), Token)).StatusCode);
    }
}
