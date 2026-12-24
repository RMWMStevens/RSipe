using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RSipe.App.Tests.Support;
using RSipe.Lib.Offers;
using RSipe.Providers.PrijsProfeet;

namespace RSipe.App.Tests;

// The PrijsProfeet source against fake answers: the page call, the filter notice, bad answers, the limits, and the logo download.
public sealed class PrijsProfeetSourceTests
{
    private const string Page =
        """{"total":2,"page":1,"page_size":100,"products":[{"product_id":"p1","retailer":"jumbo","name":"Courgette","brand":"AH","price":1.5,"original_price":2.5,"loyalty_price":1.2,"loyalty_program":"Bonuskaart","multi_buy_quantity":2,"multi_buy_price":3.0,"quantity":"250 g","unified_category":"groente-fruit","valid_from":"2026-12-07","valid_until":"2026-12-14"},{"product_id":"p2","retailer":"jumbo","name":"Ui","price":0.5,"original_price":null,"quantity":null,"unified_category":null,"valid_from":null,"valid_until":null}],"retailer_filter":null}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static PrijsProfeetSource Source(Func<HttpRequestMessage, HttpResponseMessage> answer, List<HttpRequestMessage>? seen = null) =>
        new(
            new HttpClient(new FakeHandler(request =>
            {
                seen?.Add(request);
                return answer(request);
            })),
            Options.Create(new PrijsProfeetOptions()),
            TimeProvider.System,
            NullLogger<PrijsProfeetSource>.Instance);

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GetPage_AsksTheChainAndThePage_AndReadsEveryField()
    {
        var seen = new List<HttpRequestMessage>();
        var source = Source(_ => Json(Page), seen);

        var answer = await source.GetPageAsync("jumbo", 3, Token);

        Assert.Equal(OfferPageStatus.Ok, answer.Status);
        Assert.False(answer.FilterIgnored);
        Assert.Equal(2, answer.Total);
        Assert.Equal(2, answer.Rows.Count);
        var row = answer.Rows[0];
        Assert.Equal("p1", row.ProductId);
        Assert.Equal("jumbo", row.Retailer);
        Assert.Equal("Courgette", row.Name);
        Assert.Equal("AH", row.Brand);
        Assert.Equal(1.5m, row.Price);
        Assert.Equal(2.5m, row.OriginalPrice);
        Assert.Equal(1.2m, row.LoyaltyPrice);
        Assert.Equal("Bonuskaart", row.LoyaltyProgram);
        Assert.Equal(2, row.MultiBuyQuantity);
        Assert.Equal(3.0m, row.MultiBuyPrice);
        Assert.Equal("250 g", row.Quantity);
        Assert.Equal("groente-fruit", row.UnifiedCategory);
        Assert.Equal(new DateOnly(2026, 12, 7), row.ValidFrom);
        Assert.Equal(new DateOnly(2026, 12, 14), row.ValidUntil);
        Assert.Null(answer.Rows[1].OriginalPrice);
        Assert.Null(answer.Rows[1].ValidFrom);
        Assert.Contains("retailer=jumbo", seen![0].RequestUri!.Query);
        Assert.Contains("page=3", seen[0].RequestUri!.Query);
        Assert.Contains($"page_size={IOfferSource.PageSize}", seen[0].RequestUri!.Query);
    }

    [Fact]
    public async Task GetPage_AnEstimatedEndDate_LeavesTheLastDayOut()
    {
        var body = Page.Replace("\"valid_until\":\"2026-12-14\"", "\"valid_until\":\"2026-12-14\",\"valid_until_estimated\":true");
        var source = Source(_ => Json(body));

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.Ok, answer.Status);
        Assert.Null(answer.Rows[0].ValidUntil);
        Assert.Equal(new DateOnly(2026, 12, 7), answer.Rows[0].ValidFrom);
    }

    [Fact]
    public async Task GetPage_AnIgnoredFilter_IsNamed_NotAnError()
    {
        var source = Source(_ => Json(Page.Replace("\"retailer_filter\":null", "\"retailer_filter\":{\"ignored\":[\"ah\"],\"applied\":[\"jumbo\"]}")));

        var answer = await source.GetPageAsync("ah", 1, Token);

        Assert.Equal(OfferPageStatus.Ok, answer.Status);
        Assert.True(answer.FilterIgnored);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"products\":{}}")]
    [InlineData("{\"products\":[]}")]
    [InlineData("{\"total\":\"2\",\"products\":[]}")]
    [InlineData("{\"total\":1,\"products\":[{\"product_id\":\"p1\",\"retailer\":\"jumbo\",\"name\":\"Courgette\"}]}")]
    [InlineData("{\"total\":1,\"products\":[{\"product_id\":\"p1\",\"retailer\":\"jumbo\",\"name\":\"Courgette\",\"price\":\"1.5\"}]}")]
    [InlineData("{\"total\":1,\"products\":[{\"product_id\":\"p1\",\"retailer\":\"jumbo\",\"name\":\"Courgette\",\"price\":1.5,\"valid_from\":\"yesterday\"}]}")]
    public async Task GetPage_AnAnswerThatCannotBeRead_IsFailed(string body)
    {
        var source = Source(_ => Json(body));

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.Failed, answer.Status);
    }

    [Fact]
    public async Task GetPage_429_WaitsAsTheSourceAsks()
    {
        var source = Source(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)429);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return response;
        });

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.RetryLater, answer.Status);
        Assert.Equal(TimeSpan.FromSeconds(7), answer.RetryAfter);
    }

    [Fact]
    public async Task GetPage_429WithADate_WaitsUntilThatDateOnTheInjectedClock()
    {
        var clock = new TestClock();
        var source = new PrijsProfeetSource(
            new HttpClient(new FakeHandler(_ =>
            {
                var response = new HttpResponseMessage((HttpStatusCode)429);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(clock.GetUtcNow() + TimeSpan.FromMinutes(5));
                return response;
            })),
            Options.Create(new PrijsProfeetOptions()),
            clock,
            NullLogger<PrijsProfeetSource>.Instance);

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.RetryLater, answer.Status);
        Assert.Equal(TimeSpan.FromMinutes(5), answer.RetryAfter);
    }

    [Fact]
    public async Task GetPage_AnAnswerOverTheCap_IsRefused()
    {
        var source = Source(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(new string('x', PrijsProfeetSource.AnswerMaxBytes + 1)),
        });

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.Failed, answer.Status);
    }

    [Fact]
    public async Task GetPage_ABrokenConnection_IsFailed_NotAnException()
    {
        var source = Source(_ => throw new HttpRequestException("The connection was closed."));

        var answer = await source.GetPageAsync("jumbo", 1, Token);

        Assert.Equal(OfferPageStatus.Failed, answer.Status);
    }

    [Fact]
    public async Task GetLogo_429_WaitsAsCommonsAsks()
    {
        var source = LogoSource(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)429);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(600));
            return response;
        });

        var answer = await source.GetLogoAsync("Jumbo Logo.svg", Token);

        Assert.Equal(LogoStatus.RetryLater, answer.Status);
        Assert.Equal(TimeSpan.FromSeconds(600), answer.RetryAfter);
    }

    [Fact]
    public async Task GetLogo_ARedirectOffTheWikimediaHosts_IsRefused()
    {
        var source = LogoSource(request =>
        {
            var response = Json("{}", HttpStatusCode.OK);
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://example.com/logo.svg");
            return response;
        });

        var answer = await source.GetLogoAsync("Jumbo Logo.svg", Token);

        Assert.Equal(LogoStatus.Failed, answer.Status);
    }

    [Fact]
    public async Task GetLogo_TheFileComesBack()
    {
        var bytes = "<svg/>"u8.ToArray();
        var source = LogoSource(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });

        var answer = await source.GetLogoAsync("Jumbo Logo.svg", Token);

        Assert.Equal(LogoStatus.Ok, answer.Status);
        Assert.Equal(bytes, answer.Bytes);
    }

    private static CommonsLogoSource LogoSource(Func<HttpRequestMessage, HttpResponseMessage> answer) =>
        new(
            new HttpClient(new FakeHandler(answer)),
            Options.Create(new PrijsProfeetOptions()),
            TimeProvider.System,
            NullLogger<CommonsLogoSource>.Instance);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
