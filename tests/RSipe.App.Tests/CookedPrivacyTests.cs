using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenTelemetry;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// No log line, span or metric holds a person with a recipe: the cooked rows say who ate what, and stay out of every
// log, span and metric (docs/features/cooked-meals.md).
public sealed class CookedPrivacyTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cooked_SavedReadListedAndRefused_LogsNoPersonWithARecipe()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        var mia = app.CreateClientFor("Mia");
        var bas = app.CreateClientFor("Bas");
        // The first call of a Development user adds the user.
        await mia.ListAsync();
        await bas.ListAsync();
        var miaId = await app.UserIdAsync("Mia");
        var basId = await app.UserIdAsync("Bas");
        var recipe = await app.AddPlainRecipeAsync(basId, "Bas soup");
        var group = (await (await mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await mia.PostAsJsonAsync(GroupPaths.MembersOf(group), new AddMemberRequest(basId), RSipeJsonContext.Default.AddMemberRequest, Token);
        await bas.GetAsync(GroupPaths.Invitations, Token);
        await GroupKit.AcceptAsync(bas, group, Token);

        // The sheet's people, a save, the same save again, a refused save (a stranger), an undo, the week plan and the list.
        // This factory has no test clock, so the day is the real today, inside the window the save allows.
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        await mia.GetAsync(RecipePaths.Cooked(recipe) + "?eating=g" + group, Token);
        var saved = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [miaId]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var added = (await saved.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!.Added;
        await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [miaId]), RSipeJsonContext.Default.CookedSave, Token);
        var refused = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [basId + 100]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        await mia.DeleteAsync(RecipePaths.Cooked(recipe) + "?rows=" + string.Join(',', added), Token);
        await mia.GetAsync(WeekPaths.Range(group, day, day.AddDays(6)), Token);
        await mia.ListAsync("?eating=g" + group);

        // No line holds a person's name or id together with the recipe's name or id.
        var lines = app.Logs.Lines;
        foreach (var line in lines)
        {
            var person = line.Contains("Mia", StringComparison.Ordinal) || line.Contains("Bas", StringComparison.Ordinal)
                || line.Contains($"user {miaId}", StringComparison.OrdinalIgnoreCase) || line.Contains($"user {basId}", StringComparison.OrdinalIgnoreCase);
            var recipeToo = line.Contains("soup", StringComparison.OrdinalIgnoreCase) || line.Contains($"recipe {recipe}", StringComparison.OrdinalIgnoreCase);
            Assert.False(person && recipeToo, $"A log line holds a person with a recipe: {line}");
        }
        // The refusal is logged with the recipe id and nothing of who was refused.
        Assert.Contains(lines, line => line.Contains("cooked save refused", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("cooked save refused", StringComparison.Ordinal)
            && (line.Contains("Bas", StringComparison.Ordinal) || line.Contains($"user {basId + 100}", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task Cooked_InSpansLogsAndMetrics_HoldsNoPersonWithARecipe()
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
        await mia.ListAsync();
        var miaId = await factory.UserIdAsync("Mia");
        var recipe = await factory.AddPlainRecipeAsync(miaId, "Soup");
        var day = DateOnly.FromDateTime(DateTime.UtcNow);

        // The sheet's people, a save, a refused save (a stranger), an undo and the list, all in this trace.
        await mia.GetAsync(RecipePaths.Cooked(recipe) + "?eating=me", Token);
        var saved = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [miaId]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var added = (await saved.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!.Added;
        var refused = await mia.PutAsJsonAsync(RecipePaths.Cooked(recipe), new CookedSave(day, [miaId + 100]), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        await mia.DeleteAsync(RecipePaths.Cooked(recipe) + "?rows=" + string.Join(',', added), Token);
        await mia.ListAsync("?eating=me");

        var span = await capture.WaitForSpanAsync(
            span => span.Kind == ActivityKind.Server && span.TraceId == traceId && span.GetTagItem("url.query") is not null, Token);

        // The people call's span shows that it had a query string, but its values are redacted.
        Assert.Equal("?eating=Redacted", span.GetTagItem("url.query"));
        var texts = capture.Spans.Snapshot().Where(captured => captured.TraceId == traceId).SelectMany(Texts)
            .Concat(capture.Logs.Snapshot().SelectMany(log => new[] { log.FormattedMessage ?? "", log.Body ?? "" }.Concat(
                (log.Attributes ?? []).Select(pair => $"{pair.Key}={pair.Value}"))))
            .Concat(capture.Metrics.Snapshot().SelectMany(metric => metric.MetricPoints.SelectMany(point => TagTexts(point.Tags))))
            .ToList();
        foreach (var secret in new[] { "Mia", $"user {miaId}", $"user {miaId + 100}", "eating=me" })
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
