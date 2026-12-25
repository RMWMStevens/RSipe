using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// No log line, span or metric holds a rule, an allergen, the diet, the spice limit or the value of `fits`.
public sealed class FoodRulesPrivacyTests
{
    // What the member's rules say, and what a log, a span or a metric must never hold.
    private static readonly string[] Secrets = ["Milk", "Gluten", "Vegetarian", "Vegan", "melk", "champignons", "fits=1", "fits=true", "DairyFree", "diet=1", "allergens=65", "NotSpicy", "Medium"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // A recipe of Mia's with milk that opens in a dairy free variation for Mia's rules, so the list reads variations.
    private static async Task AddRecipeWithAVariationAsync(AppFactory app)
    {
        var recipe = await app.AddRecipeAsync(await app.UserIdAsync("Mia"), "Rice", "melk");
        await app.WithDatabaseAsync(async database =>
        {
            // Above the limit the tests save, so the list marks it for its spice too.
            await database.Recipes.Where(row => row.Id == recipe).ExecuteUpdateAsync(set => set.SetProperty(row => row.Spice, RecipeSpice.Medium), Token);
            database.Set<Variation>().Add(new Variation
            {
                RecipeId = recipe,
                Name = "Without",
                Code = VariationCode.DairyFree,
                Changes = [new VariationChange { Kind = VariationChangeKind.LeaveOut, FromLine = 0 }],
            });
            return await database.SaveChangesAsync(Token);
        });
    }

    [Fact]
    public async Task Rules_SavedReadListedAndRejected_LogNothingOfTheRules()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        var mia = app.CreateClientFor("Mia");
        var milk = await app.IngredientIdAsync("melk");
        var mushrooms = await app.IngredientIdAsync("champignons");
        await mia.SetRulesAsync(DietLevel.Vegetarian, Allergens.Milk | Allergens.Gluten, [milk], [mushrooms]);
        await mia.GetRulesAsync();
        await AddRecipeWithAVariationAsync(app);
        Assert.True(Assert.Single(await mia.ListAsync("?fits=1")).FitsWithVariation);
        await mia.ListAsync();
        await mia.ListAsync("?diet=1&allergens=65");
        await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Milk | Allergens.Gluten, [milk], [mushrooms], SpiceMax: RecipeSpice.NotSpicy));
        await mia.GetRulesAsync();
        await mia.ListAsync("?fits=1");
        Assert.True(Assert.Single(await mia.ListAsync()).BreaksRules);

        var rejected = await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk, [milk], [milk]));
        var tooHot = await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk, [milk], [], SpiceMax: RecipeSpice.Hot));
        Assert.Equal(HttpStatusCode.BadRequest, tooHot.StatusCode);
        var broken = await mia.GetAsync(RecipePaths.Recipes + "?fits=maybe", Token);
        var brokenFilter = await mia.GetAsync(RecipePaths.Recipes + "?diet=nonsense", Token);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, brokenFilter.StatusCode);
        var lines = app.Logs.Lines;
        foreach (var secret in Secrets)
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
        // A 400 logs the name of the broken rule and nothing else.
        Assert.Contains(lines, line => line.Contains("Food rules: save rejected, InBothLists", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("maybe", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("nonsense", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GroupRules_SavedReadMergedAndRejected_LogNothingOfTheRules_OrOfTheGroupsName()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        var mia = app.CreateClientFor("Mia");
        var bas = app.CreateClientFor("Bas");
        await bas.ListAsync();
        var milk = await app.IngredientIdAsync("melk");
        var mushrooms = await app.IngredientIdAsync("champignons");
        await bas.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Gluten, [mushrooms], [], SpiceMax: RecipeSpice.NotSpicy));
        var group = (await (await mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Secret kitchen"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;
        await mia.PostAsJsonAsync(GroupPaths.MembersOf(group.Id), new AddMemberRequest(await app.UserIdAsync("Bas")), RSipeJsonContext.Default.AddMemberRequest, Token);
        // The invite, the accept, a refused accept, the group page's list and the sharing choice all run before the logs are read.
        await bas.GetAsync(GroupPaths.Invitations, Token);
        await GroupKit.AcceptAsync(bas, group.Id, Token);
        await mia.PostAsync(GroupPaths.Accept(group.Id + 100), content: null, Token);
        await mia.GetAsync(GroupPaths.PeopleFoodRules(group.Id), Token);
        await bas.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Gluten, [mushrooms], [], ShareWithGroups: false));
        await mia.GetAsync(GroupPaths.PeopleFoodRules(group.Id), Token);
        await mia.PutAsJsonAsync(GroupPaths.FoodRules(group.Id), new GroupFoodRulesSave(DietLevel.Vegetarian, Allergens.Milk | Allergens.Eggs, [milk], RecipeSpice.Medium), RSipeJsonContext.Default.GroupFoodRulesSave, Token);
        await mia.GetAsync(GroupPaths.FoodRules(group.Id), Token);
        await mia.GetAsync(FoodRulePaths.CheckedFoodRules, Token);
        await mia.ListAsync("?fits=1");

        var rejected = await mia.PutAsJsonAsync(GroupPaths.FoodRules(group.Id), new GroupFoodRulesSave(DietLevel.Fish, Allergens.Milk, [milk]), RSipeJsonContext.Default.GroupFoodRulesSave, Token);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var lines = app.Logs.Lines;
        // What the group's rules and the members' rules say, and the group's name, never reach a log.
        foreach (var secret in new[] { "Milk", "Eggs", "Gluten", "Vegetarian", "Vegan", "melk", "champignons", "Secret kitchen", "Fish", "NotSpicy", "Medium" })
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
        // A 400 logs the name of the broken rule, and the id of the group.
        Assert.Contains(lines, line => line.Contains("save food rules rejected, UnknownDiet", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rules_InSpansLogsAndMetrics_HoldNothingOfTheRules()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var mia = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        mia.DefaultRequestHeaders.Add("Cookie", $"{DevelopmentSignIn.CookieName}=Mia");
        // The spans of every app in the test process land in the capture: one trace on every call picks this test's own.
        var traceId = ActivityTraceId.CreateRandom();
        mia.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        var milk = await factory.IngredientIdAsync("melk");
        await mia.SetRulesAsync(DietLevel.Vegetarian, Allergens.Milk | Allergens.Gluten, [milk], []);
        await mia.GetRulesAsync();
        await AddRecipeWithAVariationAsync(factory);
        await mia.ListAsync("?fits=1");
        await mia.ListAsync("?diet=1&allergens=65");
        await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegetarian, Allergens.Milk, [milk], [], SpiceMax: RecipeSpice.NotSpicy));
        var recipe = (await mia.ListAsync())[0].Id;
        // A week plan meal with guest rules: saved, and read back by its id.
        var guests = new GuestRules(DietLevel.Vegan, Allergens.Milk | Allergens.Gluten, [new IngredientName(milk, null, null, null, null)]);
        var meal = await WeekKit.AddAsync(mia, WeekKit.Request(null, recipe) with { Guests = guests });
        Assert.Equal(HttpStatusCode.OK, (await mia.GetAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
        await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk, [milk], [milk], SpiceMax: RecipeSpice.Medium));
        var span = await capture.WaitForSpanAsync(
            span => span.Kind == ActivityKind.Server && span.TraceId == traceId && span.GetTagItem("url.query") is not null, Token);

        // The list call's span shows that it had a query string, but its values are redacted.
        Assert.Equal("?fits=Redacted", span.GetTagItem("url.query"));
        var texts = capture.Spans.Snapshot().Where(captured => captured.TraceId == traceId).SelectMany(Texts)
            .Concat(capture.Logs.Snapshot().SelectMany(log => new[] { log.FormattedMessage ?? "", log.Body ?? "" }.Concat(
                (log.Attributes ?? []).Select(pair => $"{pair.Key}={pair.Value}"))))
            .Concat(capture.Metrics.Snapshot().SelectMany(metric => metric.MetricPoints.SelectMany(point => TagTexts(point.Tags))))
            .ToList();
        foreach (var secret in Secrets)
        {
            Assert.DoesNotContain(texts, text => text.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static IEnumerable<string> Texts(Activity span) =>
        span.TagObjects.Select(pair => $"{pair.Key}={pair.Value}").Append(span.DisplayName);

    private static IEnumerable<string> TagTexts(ReadOnlyTagCollection tags)
    {
        foreach (var tag in tags)
        {
            yield return $"{tag.Key}={tag.Value}";
        }
    }
}
