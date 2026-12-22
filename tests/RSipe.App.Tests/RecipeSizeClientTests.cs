using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The client side of the size rule: any 413 is a result of its own, and the rule has its text in both languages.</summary>
public sealed class RecipeSizeClientTests
{
    private const string TooBigEnglish = "This recipe is too long to save. Shorten a step, the description or a variation, or remove one.";

    // Apache answers a body over its limit with an HTML page, not with the app's problem details.
    private const string ApacheBody = "<!DOCTYPE HTML><html><head><title>413 Request Entity Too Large</title></head><body><h1>Request Entity Too Large</h1></body></html>";

    private static RecipeApi Api(HttpStatusCode status, string body, string mediaType)
    {
        var http = new HttpClient(new Handler(status, body, mediaType)) { BaseAddress = new Uri("http://localhost") };
        return new RecipeApi(http, NullLogger<RecipeApi>.Instance, new RecipeMemory(), RecipeKit.Eating(http), RecipeKit.Status(), RecipeKit.Kept());
    }

    [Theory]
    [InlineData(ApacheBody, "text/html")]
    [InlineData("""{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.14","title":"Request Entity Too Large","status":413}""", "application/problem+json")]
    public async Task Save_A413FromApacheOrFromTheApp_IsTooLarge(string body, string mediaType)
    {
        var api = Api(HttpStatusCode.RequestEntityTooLarge, body, mediaType);
        var recipe = Small();
        var variation = new ContributedVariationSave(1, "Vegan", [], []);

        Assert.Equal(ApiOutcome.TooLarge, (await api.CreateAsync(recipe)).Outcome);
        Assert.Equal(ApiOutcome.TooLarge, (await api.SaveAsync(3, recipe)).Outcome);
        Assert.Equal(ApiOutcome.TooLarge, (await api.AddVariationAsync(3, variation)).Outcome);
        Assert.Equal(ApiOutcome.TooLarge, (await api.SaveVariationAsync(3, 4, variation)).Outcome);
    }

    [Fact]
    public async Task Save_AnotherFailureStatus_IsStillFailed()
    {
        var api = Api(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html");

        Assert.Equal(ApiOutcome.Failed, (await api.CreateAsync(Small())).Outcome);
    }

    [Fact]
    public void TooBig_IsTheMessageForTheWholeRecipe()
    {
        Assert.Equal(TooBigEnglish, RecipeText.TooBig(new EnglishWords()));
        Assert.Equal(TooBigEnglish, RecipeText.Rule(new EnglishWords(), new RuleError(RecipeRules.BodyField, RecipeRule.TooBig)));
    }

    [Fact]
    public void Check_ADraftOverTheBudget_ReportsTheRuleOnTheWholeRecipe()
    {
        var existing = new ContributedVariation(
            12, "Bo", true, true, false,
            new RecipeVariation("Vegan", [], [new RecipeVariationStep("Serve.", null, false, null, -1)], VariationCode.Vegan),
            []);
        var recipe = new RecipeDetails(
            5, "Satay", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Ann", 3, [], [new RecipeStep("Cook.", null, false)], [], [existing]);
        var draft = ContributedDraft.Of(recipe, existing);
        draft.Variation.Steps[0].Step.Text = new string('a', RecipeRules.BodyMax);

        var errors = draft.Check("en", out _);

        Assert.Contains(new RuleError("recipe", RecipeRule.TooBig), errors);
    }

    private static RecipeSave Small() => RSipe.Lib.Tests.Recipes.SizedRecipes.Recipe(2_000);

    private sealed class Handler(HttpStatusCode status, string body, string mediaType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
    }
}
