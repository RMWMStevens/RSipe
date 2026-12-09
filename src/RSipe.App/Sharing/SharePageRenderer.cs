using System.Text;
using RSipe.Lib.Cooking;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Sharing;

/// <summary>
/// Writes the public pages as HTML text: the shared recipe, the page of a stopped or unknown link,
/// and the page for too many requests. No script, no inline style and no app: the page's look is
/// <c>/css/share.css</c>. Every value from a recipe is HTML-encoded.
/// </summary>
public static class SharePageRenderer
{
    private const string AppIcon = "/app/icons/rsipe-512.png";
    private const int DescriptionMax = 200;

    /// <summary>The recipe page, with the tags chat apps read for a preview.</summary>
    public static string Recipe(RecipeDetails recipe, string code, string siteUrl, SharePageText text)
    {
        var html = new StringBuilder();
        var description = Description(recipe, text);
        var pageUrl = $"{siteUrl}{SharePaths.Public}/{code}";

        Head(html, text, $"{recipe.Name} · RSipe", description, preview: new Preview(recipe.Name, pageUrl, siteUrl));
        html.Append("<body>\n<header class=\"site-header\"><span class=\"brand\">RSipe</span></header>\n<main>\n<article>\n");
        html.Append("<div class=\"recipe-head\">\n<h1>").Append(E(recipe.Name)).Append("</h1>\n");
        Source(html, recipe, text);
        if (!string.IsNullOrEmpty(recipe.Description))
            html.Append("<p class=\"description\">").Append(E(recipe.Description)).Append("</p>\n");
        html.Append("</div>\n");
        Tiles(html, recipe, text);
        Ingredients(html, recipe, text);
        Steps(html, recipe, text);
        html.Append("</article>\n</main>\n<footer>").Append(E(text["ShareFooter"])).Append("</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    /// <summary>The page of a stopped or unknown link: the same for both.</summary>
    public static string Gone(SharePageText text) =>
        Notice(text, text["ShareGoneTitle"], text["ShareGoneText"], text["ShareGoneFooter"], gone: true);

    public static string TooMany(SharePageText text) =>
        Notice(text, text["ShareTooManyTitle"], text["ShareTooManyText"], text["ShareGoneFooter"], gone: false);

    private static string Notice(SharePageText text, string title, string message, string footer, bool gone)
    {
        var html = new StringBuilder();
        Head(html, text, $"{title} · RSipe", message, preview: null);
        html.Append("<body>\n<header class=\"site-header\"><span class=\"brand\">RSipe</span></header>\n<main class=\"notice\">\n");
        if (gone)
        {
            // A broken link.
            html.Append("<svg width=\"56\" height=\"56\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1M4 4l16 16\"/></svg>\n");
        }

        html.Append("<h1>").Append(E(title)).Append("</h1>\n<p>").Append(E(message)).Append("</p>\n</main>\n<footer>")
            .Append(E(footer)).Append("</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    private sealed record Preview(string Title, string PageUrl, string SiteUrl);

    private static void Head(StringBuilder html, SharePageText text, string title, string description, Preview? preview)
    {
        html.Append("<!doctype html>\n<html lang=\"").Append(text.Language).Append("\">\n<head>\n<meta charset=\"utf-8\">\n");
        html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<title>").Append(E(title)).Append("</title>\n");
        html.Append("<meta name=\"description\" content=\"").Append(E(description)).Append("\">\n");
        html.Append("<meta name=\"robots\" content=\"noindex\">\n");
        html.Append("<meta name=\"color-scheme\" content=\"light dark\">\n");
        if (preview is not null)
        {
            Meta(html, "og:title", preview.Title);
            Meta(html, "og:description", description);
            Meta(html, "og:image", $"{preview.SiteUrl}{AppIcon}");
            Meta(html, "og:url", preview.PageUrl);
            Meta(html, "og:type", "article");
            Meta(html, "og:site_name", "RSipe");
            html.Append("<meta name=\"twitter:card\" content=\"summary\">\n");
        }

        html.Append("<link rel=\"stylesheet\" href=\"/css/share.css\">\n");
        html.Append("<link rel=\"icon\" type=\"image/png\" href=\"/app/icons/rsipe-192.png\">\n</head>\n");
    }

    private static void Meta(StringBuilder html, string property, string content) =>
        html.Append("<meta property=\"").Append(property).Append("\" content=\"").Append(E(content)).Append("\">\n");

    // The description, else the facts of the recipe, else the line every shared page ends with.
    private static string Description(RecipeDetails recipe, SharePageText text)
    {
        if (!string.IsNullOrWhiteSpace(recipe.Description))
        {
            var oneLine = string.Join(' ', recipe.Description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return oneLine.Length <= DescriptionMax ? oneLine : oneLine[..(DescriptionMax - 1)].TrimEnd() + "…";
        }

        var facts = new List<string>();
        if (recipe.Types != RecipeTypes.None)
            facts.Add(text.Types(recipe.Types));
        if (recipe.ReadyInMinutes is { } minutes)
            facts.Add($"{text["ReadyIn"]} {text.Minutes(minutes)}");
        facts.Add($"{text[$"Serves{recipe.YieldUnit}"]} {text.Yield(recipe.YieldAmount, recipe.YieldUnit)}");
        return string.Join(" · ", facts);
    }

    // The source badge with its link, and who made the recipe when the link allows a name. Without a
    // name, the line holds the badge alone, or nothing for a recipe of the author's own.
    private static void Source(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        var author = string.IsNullOrEmpty(recipe.AuthorName) ? null : recipe.AuthorName;
        if (recipe.SourceKind is SourceKind.Website or SourceKind.Product)
        {
            var label = SourceLabel(recipe);
            if (label.Length == 0 && author is null)
                return;

            html.Append("<p class=\"source\">");
            if (label.Length > 0)
            {
                var link = recipe.SourceLink is { } href && IsWebLink(href) ? href : null;
                html.Append(link is null ? "<span class=\"source-badge\">" : $"<a class=\"source-badge\" href=\"{E(link)}\" target=\"_blank\" rel=\"noopener noreferrer\">");
                html.Append(SourceIcon(recipe.SourceKind)).Append(E(label));
                if (link is not null)
                    html.Append(" <span class=\"visually-hidden\">").Append(E(text["OpensInNewTab"])).Append("</span>");
                html.Append(link is null ? "</span>" : "</a>");
            }

            if (author is not null)
                html.Append(label.Length > 0 ? " " : "").Append("<span class=\"note\">").Append(E(text["AdaptedBy", author])).Append("</span>");
            html.Append("</p>\n");
            return;
        }

        if (author is not null)
            html.Append("<p class=\"source\"><span class=\"note\">").Append(E(text["By", author])).Append("</span></p>\n");
    }

    // The site's name, or the brand with the product's name when there is one.
    private static string SourceLabel(RecipeDetails recipe) => recipe.SourceKind == SourceKind.Product && !string.IsNullOrEmpty(recipe.SourceName)
        ? $"{recipe.SourceBrand} · {recipe.SourceName}"
        : (recipe.SourceKind == SourceKind.Product ? recipe.SourceBrand : recipe.SourceName) ?? "";

    private static bool IsWebLink(string link) =>
        link.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || link.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    // A globe for a website, a box for a product, as the app's source badge draws them.
    private static string SourceIcon(SourceKind kind) => kind == SourceKind.Product
        ? "<svg width=\"16\" height=\"16\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"M3 7l9-4 9 4v10l-9 4-9-4V7z\"/><path d=\"M3 7l9 4 9-4M12 11v10\"/></svg>"
        : "<svg width=\"16\" height=\"16\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18\"/></svg>";

    private static void Tiles(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        html.Append("<dl class=\"tiles\">\n");
        if (recipe.Types != RecipeTypes.None)
        {
            var label = text[RecipeTypeOrder.Split(recipe.Types).Count() == 1 ? "TypeLabel" : "TypesLabel"];
            Tile(html, label, text.Types(recipe.Types));
        }

        if (recipe.ReadyInMinutes is { } minutes)
            Tile(html, text["ReadyIn"], text.Minutes(minutes));
        Tile(html, text[$"Serves{recipe.YieldUnit}"], text.Yield(recipe.YieldAmount, recipe.YieldUnit));
        html.Append("</dl>\n");
    }

    private static void Tile(StringBuilder html, string label, string value) =>
        html.Append("<div class=\"tile\"><dt>").Append(E(label)).Append("</dt><dd>").Append(E(value)).Append("</dd></div>\n");

    private static void Ingredients(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        html.Append("<section aria-labelledby=\"ingredients-title\">\n<h2 id=\"ingredients-title\">")
            .Append(E(text["IngredientsTitle"])).Append("</h2>\n");
        foreach (var group in IngredientGroup.Of(recipe.Ingredients))
        {
            if (group.Section is not null)
                html.Append("<h3>").Append(E(group.Section)).Append("</h3>\n");

            html.Append("<ul class=\"ingredient-lines\">\n");
            foreach (var line in group.Lines)
            {
                html.Append("<li>");
                if (text.Amount(line.Amount, line.Unit) is { Length: > 0 } amount)
                    html.Append("<strong class=\"amount\">").Append(E(amount)).Append("</strong> ");
                html.Append(E(IngredientText.Name(line.Ingredient, line.Amount, line.Unit, text.Language)));
                if (!string.IsNullOrEmpty(line.Note))
                    html.Append(", <span class=\"note\">").Append(E(line.Note)).Append("</span>");
                html.Append("</li>\n");
            }

            html.Append("</ul>\n");
        }

        html.Append("</section>\n");
    }

    private static void Steps(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        if (recipe.Steps.Count == 0)
            return;

        html.Append("<section aria-labelledby=\"steps-title\">\n<h2 id=\"steps-title\">").Append(E(text["StepsTitle"])).Append("</h2>\n");
        var ordered = CookingSteps.Of(recipe.StepLayout, recipe.Steps);
        if (ordered.Grouped)
        {
            var prep = ordered.Steps.Take(ordered.PrepCount).ToArray();
            var cook = ordered.Steps.Skip(ordered.PrepCount).ToArray();
            if (prep.Length > 0)
                StepList(html, text, text["Prep"], prep, start: 1);
            if (cook.Length > 0)
                StepList(html, text, text["Cook"], cook, start: prep.Length + 1);
        }
        else
        {
            StepList(html, text, heading: null, ordered.Steps, start: 1);
        }

        html.Append("</section>\n");
    }

    private static void StepList(StringBuilder html, SharePageText text, string? heading, IReadOnlyList<RecipeStep> steps, int start)
    {
        if (heading is not null)
            html.Append("<h3>").Append(E(heading)).Append("</h3>\n");

        html.Append("<ol class=\"step-list\" start=\"").Append(start).Append("\">\n");
        foreach (var step in steps)
        {
            html.Append("<li>").Append(E(step.Text));
            if (step.DurationMinutes is { } minutes)
                html.Append(" <span class=\"note\">· ").Append(E(text.Minutes(minutes))).Append("</span>");
            html.Append("</li>\n");
        }

        html.Append("</ol>\n");
    }

    // Every attribute value here is in double quotes, so these five characters are all that need encoding.
    // Not WebUtility.HtmlEncode: it writes letters such as "ë" and "·" as numbers.
    private static string E(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);
}
