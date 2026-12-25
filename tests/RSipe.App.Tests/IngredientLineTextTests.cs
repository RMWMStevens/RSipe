using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>What one ingredient line writes, rendered as the app renders it.</summary>
public sealed partial class IngredientLineTextTests
{
    // A space stands between the amount and the name: on paper, and in copied text, nothing else parts them.
    [Theory]
    [InlineData("", "2 tbsp olive oil")]
    [InlineData("nl", "2 el olijfolie")]
    public async Task Line_InTheAppsLanguageOrAnother_PartsTheAmountFromTheName(string language, string expected)
    {
        var html = await RenderAsync("en", language);

        Assert.Equal($"{expected}, note", Text(html));
    }

    [Fact]
    public async Task Line_InAnotherLanguage_MarksTheAmountTheNameAndTheNote()
    {
        var html = await RenderAsync("en", "nl");

        Assert.Equal(3, html.Split("lang=\"nl\"").Length - 1);
    }

    private static async Task<string> RenderAsync(string app, string language)
    {
        await using var services = new ServiceCollection()
            .AddSingleton<IStringLocalizer<Strings>>(new EnglishWords())
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var before = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentUICulture = new CultureInfo(app);
            try
            {
                var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    ["Amount"] = 2m,
                    ["Unit"] = Unit.Tablespoon,
                    ["Ingredient"] = new IngredientName(1, "olijfolie", null, "olive oil", null),
                    ["Note"] = "note",
                    ["Language"] = language.Length > 0 ? language : null,
                });
                return (await renderer.RenderComponentAsync<IngredientLineText>(parameters)).ToHtmlString();
            }
            finally
            {
                CultureInfo.CurrentUICulture = before;
            }
        });
    }

    // The text a browser shows: without the tags, with each run of white space as one space.
    private static string Text(string html) =>
        WhiteSpace().Replace(WebUtility.HtmlDecode(Tag().Replace(html, "")), " ").Trim();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
