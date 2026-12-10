using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenTelemetry;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// No log line, span or metric holds a rule, an allergen, the diet or the value of `fits`.
public sealed class FoodRulesPrivacyTests
{
    // What the member's rules say, and what a log, a span or a metric must never hold.
    private static readonly string[] Secrets = ["Milk", "Gluten", "Vegetarian", "Vegan", "melk", "champignons", "fits=1", "fits=true"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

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
        await mia.ListAsync("?fits=1");
        await mia.ListAsync();

        var rejected = await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk, [milk], [milk]));
        var broken = await mia.GetAsync(RecipePaths.Recipes + "?fits=maybe", Token);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        var lines = app.Logs.Lines;
        foreach (var secret in Secrets)
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        // A 400 logs the name of the broken rule and nothing else.
        Assert.Contains(lines, line => line.Contains("Food rules: save rejected, InBothLists", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("maybe", StringComparison.Ordinal));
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
        var milk = await factory.IngredientIdAsync("melk");
        await mia.SetRulesAsync(DietLevel.Vegetarian, Allergens.Milk | Allergens.Gluten, [milk], []);
        await mia.GetRulesAsync();
        // The spans of every app in the test process land in the capture: the list call is picked by its trace.
        var traceId = ActivityTraceId.CreateRandom();
        using var listRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(RecipePaths.Recipes + "?fits=1", UriKind.Relative));
        listRequest.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        Assert.Equal(HttpStatusCode.OK, (await mia.SendAsync(listRequest, Token)).StatusCode);
        await mia.PutRulesAsync(new FoodRulesSave(DietLevel.Vegan, Allergens.Milk, [milk], [milk]));
        var span = await capture.WaitForSpanAsync(span => span.Kind == ActivityKind.Server && span.TraceId == traceId, Token);

        // The list call's span shows that it had a query string, but its values are redacted.
        Assert.Equal("?fits=Redacted", span.GetTagItem("url.query"));
        var texts = capture.Spans.Snapshot().Where(captured => captured.TraceId == traceId).SelectMany(Texts)
            .Concat(capture.Logs.Snapshot().SelectMany(log => new[] { log.FormattedMessage ?? "", log.Body ?? "" }.Concat(
                (log.Attributes ?? []).Select(pair => $"{pair.Key}={pair.Value}"))))
            .Concat(capture.Metrics.Snapshot().SelectMany(metric => metric.MetricPoints.SelectMany(point => TagTexts(point.Tags))))
            .ToList();
        foreach (var secret in Secrets)
            Assert.DoesNotContain(texts, text => text.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> Texts(Activity span) =>
        span.TagObjects.Select(pair => $"{pair.Key}={pair.Value}").Append(span.DisplayName);

    private static IEnumerable<string> TagTexts(ReadOnlyTagCollection tags)
    {
        foreach (var tag in tags)
            yield return $"{tag.Key}={tag.Value}";
    }
}
