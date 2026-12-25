using System.Text;
using RSipe.App.Hosting;
using RSipe.Lib.Cooking;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Text;

namespace RSipe.App.Sharing;

/// <summary>
/// Writes the public pages as HTML text: the shared recipe, the page of a stopped or unknown link,
/// and the page for too many requests. No script, no inline style and no app: the page's look is
/// <c>/css/share.css</c>. Every value from a recipe is HTML-encoded.
/// </summary>
public static class SharePageRenderer
{
    private const string AppIcon = "/img/rsipe-logo-512.png";
    private const string SmallIcon = "/app/icons/rsipe-logo-192.png";

    private const string CopyIcon = "<svg width=\"16\" height=\"16\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><rect x=\"9\" y=\"9\" width=\"12\" height=\"12\" rx=\"2\"/><path d=\"M5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1\"/></svg>";

    // The logo, which is decorative, and the name. SmallIcon is also the page's favicon, so it loads once.
    private const string Header = "<header class=\"site-header\"><span class=\"brand\"><img class=\"brand-mark\" src=\"" + SmallIcon
        + "\" alt=\"\" width=\"28\" height=\"28\">RSipe</span></header>\n";
    private const int DescriptionMax = 200;

    /// <summary>
    /// The recipe page, with the tags chat apps read for a preview. A reader whose language differs from the recipe's gets the machine
    /// translation when one exists, with a link to the original (<paramref name="showOriginal"/> shows the original, with a link back).
    /// </summary>
    public static string Recipe(RecipeDetails recipe, string code, string siteUrl, SharePageText text, bool showOriginal = false)
    {
        var translatable = recipe.IsTranslatedFor(text.Language);
        var translated = translatable && !showOriginal;
        // A corrected text says so, without a name: no member's name goes outside the app.
        var improved = translated && recipe.ImprovedBy(text.Language).Length > 0;
        if (translated)
        {
            recipe = recipe.In(text.Language);
        }

        // The recipe's text is in the page's language when it is the translation; else in the language the author wrote it in.
        var lang = translated ? "" : LangAttribute(recipe.Language, text.Language);

        var html = new StringBuilder();
        var description = Description(recipe, text);
        var pageUrl = $"{siteUrl}{SharePaths.Page(code)}";

        // The top photo is the dish photo, else the box photo; the box photo by the badge only when it is not the top one.
        var top = recipe.DishPhoto ?? recipe.BoxPhoto;
        var topUrl = top is null ? $"{siteUrl}{AppIcon}" : $"{siteUrl}{PhotoPaths.Shared(code, top.Name)}";
        Head(html, text, $"{recipe.Name} · RSipe", description, preview: new Preview(recipe.Name, pageUrl, topUrl, top is not null));
        html.Append("<body>\n").Append(Header).Append("<main>\n<article>\n");
        html.Append("<div class=\"recipe-head\">\n<h1").Append(lang).Append('>').Append(Encode(recipe.Name)).Append("</h1>\n");
        if (top is not null)
        {
            html.Append("<img class=\"share-photo\" src=\"").Append(Encode(PhotoPaths.Shared(code, top.Name))).Append("\" width=\"")
                .Append(top.Width).Append("\" height=\"").Append(top.Height).Append("\" alt=\"\">\n");
        }

        Source(html, recipe, text, code, withBoxPhoto: recipe.DishPhoto is not null);
        PhotoCredit(html, recipe, text);
        BasedOn(html, recipe, text);
        if (!string.IsNullOrEmpty(recipe.Description))
        {
            html.Append("<p class=\"description\"").Append(lang).Append('>').Append(Encode(recipe.Description)).Append("</p>\n");
        }
        if (translatable)
        {
            html.Append("<p class=\"note translation-note\">")
                .Append(Encode(text[showOriginal ? "OriginalNotice" : improved ? "ShareTranslatedImprovedNotice" : "TranslatedNotice"])).Append(" · <a href=\"")
                .Append(showOriginal ? Encode(SharePaths.Page(code)) : "?original=1").Append("\">")
                .Append(Encode(text[showOriginal ? "ShowTranslation" : "ShowOriginal"])).Append("</a></p>\n");
        }

        html.Append("</div>\n");

        Tiles(html, recipe, text);
        Labels(html, recipe, text);
        Nutrition(html, recipe, text);
        Ingredients(html, recipe, text, lang);
        Steps(html, recipe, text, lang);
        html.Append("</article>\n</main>\n<footer>").Append(Encode(text["ShareFooter"])).Append("</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    /// <summary>The page of a stopped or unknown link: the same for both.</summary>
    public static string Gone(SharePageText text) =>
        Notice(text, text["ShareGoneTitle"], text["ShareGoneText"], text["ShareNoticeFooter"], gone: true);

    public static string TooMany(SharePageText text) =>
        Notice(text, text["ShareTooManyTitle"], text["ShareTooManyText"], text["ShareNoticeFooter"], gone: false);

    private static string Notice(SharePageText text, string title, string message, string footer, bool gone)
    {
        var html = new StringBuilder();
        Head(html, text, $"{title} · RSipe", message, preview: null);
        html.Append("<body>\n").Append(Header).Append("<main class=\"notice\">\n");
        if (gone)
        {
            // A broken link.
            html.Append("<svg width=\"56\" height=\"56\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1M4 4l16 16\"/></svg>\n");
        }

        html.Append("<h1>").Append(Encode(title)).Append("</h1>\n<p>").Append(Encode(message)).Append("</p>\n</main>\n<footer>")
            .Append(Encode(footer)).Append("</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    private sealed record Preview(string Title, string PageUrl, string ImageUrl, bool HasPhoto);

    private static void Head(StringBuilder html, SharePageText text, string title, string description, Preview? preview)
    {
        html.Append("<!doctype html>\n<html lang=\"").Append(text.Language).Append("\">\n<head>\n<meta charset=\"utf-8\">\n");
        html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<title>").Append(Encode(title)).Append("</title>\n");
        html.Append("<meta name=\"description\" content=\"").Append(Encode(description)).Append("\">\n");
        html.Append("<meta name=\"robots\" content=\"noindex\">\n");
        html.Append("<meta name=\"color-scheme\" content=\"light dark\">\n");
        if (preview is not null)
        {
            Meta(html, "og:title", preview.Title);
            Meta(html, "og:description", description);
            Meta(html, "og:image", preview.ImageUrl);
            Meta(html, "og:url", preview.PageUrl);
            Meta(html, "og:type", "article");
            Meta(html, "og:site_name", "RSipe");
            html.Append("<meta name=\"twitter:card\" content=\"").Append(preview.HasPhoto ? "summary_large_image" : "summary").Append("\">\n");
        }

        html.Append("<link rel=\"stylesheet\" href=\"/css/share.css\">\n");
        html.Append("<link rel=\"icon\" type=\"image/png\" href=\"").Append(SmallIcon).Append("\">\n</head>\n");
    }

    private static void Meta(StringBuilder html, string property, string content) =>
        html.Append("<meta property=\"").Append(property).Append("\" content=\"").Append(Encode(content)).Append("\">\n");

    // The description on one line, cut to DescriptionMax; without one, the types, ready-in time and yield.
    private static string Description(RecipeDetails recipe, SharePageText text)
    {
        if (!string.IsNullOrWhiteSpace(recipe.Description))
        {
            var oneLine = string.Join(' ', recipe.Description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return TextCut.Shorten(oneLine, DescriptionMax);
        }

        var facts = new List<string>();
        if (recipe.Types != RecipeTypes.None)
        {
            facts.Add(text.Types(recipe.Types));
        }
        if (recipe.ReadyInMinutes is { } minutes)
        {
            facts.Add($"{text["ReadyIn"]} {text.Minutes(minutes)}");
        }
        facts.Add($"{text[$"Serves{recipe.YieldUnit}"]} {text.Yield(recipe.YieldAmount, recipe.YieldUnit)}");
        return string.Join(" · ", facts);
    }

    // The source badge with its link, and who made the recipe when the link allows a name. Without a
    // name, the line holds the badge alone (with the small box photo when the dish photo is on top),
    // or nothing for a recipe of the author's own.
    private static void Source(StringBuilder html, RecipeDetails recipe, SharePageText text, string code, bool withBoxPhoto)
    {
        var author = string.IsNullOrEmpty(recipe.AuthorName) ? null : recipe.AuthorName;
        if (recipe.SourceKind is SourceKind.Website or SourceKind.Product)
        {
            var label = SourceLabel.Of(recipe);
            if (label.Length == 0 && author is null)
                return;

            html.Append("<p class=\"source\">");
            if (label.Length > 0)
            {
                var link = recipe.SourceLink is { } href && RecipeRules.IsWebLink(href) ? href : null;
                html.Append(link is null ? "<span class=\"source-badge\">" : $"<a class=\"source-badge\" href=\"{Encode(link)}\" target=\"_blank\" rel=\"noopener noreferrer\">");
                html.Append(SourceIcon(recipe.SourceKind)).Append(Encode(label));
                if (link is not null)
                {
                    html.Append(" <span class=\"visually-hidden\">").Append(Encode(text["OpensInNewTab"])).Append("</span>");
                }
                html.Append(link is null ? "</span>" : "</a>");
            }

            if (withBoxPhoto && recipe.BoxPhoto is { } box)
            {
                html.Append(label.Length > 0 ? " " : "").Append("<img class=\"source-photo\" src=\"").Append(Encode(PhotoPaths.Shared(code, box.Name, small: true))).Append("\" width=\"")
                    .Append(box.SmallWidth).Append("\" height=\"").Append(box.SmallHeight).Append("\" alt=\"\">");
            }

            if (author is not null)
            {
                html.Append(label.Length > 0 ? " " : "").Append("<span class=\"note\">").Append(Encode(text["AdaptedBy", author])).Append("</span>");
            }
            html.Append("</p>\n");
            return;
        }

        if (author is not null)
        {
            html.Append("<p class=\"source\"><span class=\"note\">").Append(Encode(text["By", author])).Append("</span></p>\n");
        }
    }

    // What a copy was made from: a link to the original in the app, or plain text when it was deleted.
    private static void BasedOn(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        if (recipe.BasedOn is not { } basedOn)
        {
            return;
        }

        var tag = basedOn.RecipeId is null ? "span" : "a";
        html.Append("<p class=\"source\"><").Append(tag).Append(" class=\"source-badge based-on\"");
        if (basedOn.RecipeId is { } id)
        {
            html.Append(" href=\"").Append(ClientHostingExtensions.BasePath).Append("/recipes/").Append(id).Append('"');
        }
        var lang = LangAttribute(basedOn.Language, text.Language);
        var name = lang.Length == 0 ? Encode(basedOn.Name) : $"<span{lang}>{Encode(basedOn.Name)}</span>";
        html.Append('>').Append(CopyIcon).Append("<span>")
            .Append(Encode(text["ShareBasedOn", "{0}"]).Replace("{0}", name, StringComparison.Ordinal))
            .Append("</span></").Append(tag).Append("></p>\n");
    }

    // A box photo taken from Open Food Facts is under CC BY-SA: the credit shows wherever the photo does, linked to the box's page there.
    private static void PhotoCredit(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        if (recipe.BoxPhoto is not { FromOpenFoodFacts: true })
        {
            return;
        }

        var address = Barcode.TryNormalize(recipe.SourceBarcode, out var barcode) ? OpenFoodFactsLinks.Product(barcode) : OpenFoodFactsLinks.Home;
        html.Append("<p class=\"note photo-credit\"><a href=\"").Append(Encode(address))
            .Append("\" target=\"_blank\" rel=\"noopener noreferrer\">").Append(Encode(text["SharePhotoCreditOpenFoodFacts"]))
            .Append(" <span class=\"visually-hidden\">").Append(Encode(text["OpensInNewTab"])).Append("</span></a>, ")
            .Append("<a href=\"").Append(Encode(text["SharePhotoLicenseLink"])).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">CC BY-SA <span class=\"visually-hidden\">")
            .Append(Encode(text["OpensInNewTab"])).Append("</span></a></p>\n");
    }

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
        {
            Tile(html, text["ReadyIn"], text.Minutes(minutes));
        }

        if (recipe.Seasons != RecipeSeasons.None)
        {
            var label = text[RecipeSeasonOrder.Split(recipe.Seasons).Count() == 1 ? "SeasonLabel" : "SeasonsLabel"];
            Tile(html, label, text.Seasons(recipe.Seasons));
        }

        if (recipe.Style != RecipeStyle.None)
        {
            Tile(html, text["StyleLabel"], text["Style" + recipe.Style]);
        }

        if (recipe.Spice != RecipeSpice.None)
        {
            Tile(html, text["SpiceLabel"], text["Spice" + recipe.Spice]);
        }

        Tile(html, text[$"Serves{recipe.YieldUnit}"], text.Yield(recipe.YieldAmount, recipe.YieldUnit));
        html.Append("</dl>\n");
    }

    private static void Tile(StringBuilder html, string label, string value) =>
        html.Append("<div class=\"tile\"><dt>").Append(Encode(label)).Append("</dt><dd>").Append(Encode(value)).Append("</dd></div>\n");

    // The diet and allergen row, as the app's RecipeLabelRow draws it, for the recipe as written.
    private static void Labels(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        var labels = RecipeLabels.Of(recipe.Ingredients.Select(line => line.Ingredient));
        if (labels.IsEmpty)
            return;

        html.Append("<div class=\"label-row\" role=\"group\" aria-label=\"").Append(Encode(text["ShareLabelsTitle"])).Append("\">\n");
        // With no unknown ingredient every diet is known, so a row with no chip has an unknown line only.
        if (labels.Diet is not null || labels.Allergens != Allergens.None)
        {
            html.Append("<ul class=\"label-chips\">\n");
            if (labels.Diet is { } diet)
            {
                Chip(html, LabelIcons.Diet(diet), text[$"ShareLabelDiet{diet}"], "label-chip label-diet");
            }
            foreach (var allergen in FoodRulesRules.SingleAllergens.Where(flag => labels.Allergens.HasFlag(flag)))
            {
                Chip(html, LabelIcons.Allergen(allergen), text[$"ShareAllergen{allergen}"], "label-chip");
            }
            if (labels.Allergens == Allergens.None && labels.Unknown.Count == 0)
            {
                html.Append("<li class=\"label-chip label-none\">").Append(Encode(text["ShareLabelsNoAllergens"])).Append("</li>\n");
            }
            html.Append("</ul>\n");
        }

        if (labels.Unknown.Count > 0)
        {
            var names = string.Join(", ", labels.Unknown.Select(ingredient => IngredientText.Name(ingredient, null, Unit.None, text.Language)));
            html.Append("<p class=\"note label-unknown\">").Append(Encode(text["ShareLabelsUnknown", names])).Append("</p>\n");
        }

        html.Append("</div>\n");
    }

    // The nutrition of one portion, as the app's NutritionBlock shows it: the values open, the note and the source
    // behind an (i). The (i) is a details, so the page needs no script. The numbers come from the same RecipeNutrition,
    // for the recipe as written.
    private static void Nutrition(StringBuilder html, RecipeDetails recipe, SharePageText text)
    {
        var nutrition = RecipeNutrition.Of(recipe.Ingredients, recipe.YieldAmount, recipe.YieldUnit);
        if (nutrition.IsEmpty)
            return;

        var notCounted = nutrition.NotCounted.Count == 0
            ? ""
            : text["ShareNutritionNotCounted", string.Join(", ", nutrition.NotCounted.Select(ingredient => IngredientText.Name(ingredient, null, Unit.None, text.Language)))];
        if (nutrition.Counted == 0)
        {
            html.Append("<p class=\"note nutrition-none\">").Append(Encode(notCounted)).Append("</p>\n");
            return;
        }

        html.Append("<section class=\"nutrition\" aria-labelledby=\"nutrition-title\">\n<p id=\"nutrition-title\" class=\"nutrition-title\">")
            .Append(Encode($"{text[$"ShareNutritionPer{nutrition.Portion}"]} · {text["ShareNutritionAbout", text.Kcal(nutrition.Kcal) + " kcal"]}"))
            .Append("</p>\n<dl class=\"nutrition-facts\">\n");
        Fact(html, text["ShareNutritionProtein"], text.Grams(nutrition.Protein), text);
        Fact(html, text["ShareNutritionCarbohydrate"], text.Grams(nutrition.Carbohydrate), text);
        Fact(html, text["ShareNutritionFat"], text.Grams(nutrition.Fat), text);
        html.Append("</dl>\n");
        if (notCounted.Length > 0)
        {
            html.Append("<p class=\"note nutrition-not-counted\">").Append(Encode(notCounted)).Append("</p>\n");
        }

        html.Append("<details class=\"nutrition-info\">\n<summary>")
            .Append("<svg width=\"20\" height=\"20\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 16v-4M12 8h.01\"/></svg>")
            .Append("<span class=\"visually-hidden\">").Append(Encode(text["ShareNutritionInfoLabel"])).Append("</span></summary>\n")
            .Append("<p class=\"note\">").Append(Encode(text["ShareNutritionNote"])).Append("</p>\n")
            .Append("<p class=\"note nutrition-source\">").Append(Encode(text["ShareNutritionSource"]))
            .Append(" <a href=\"").Append(Encode(text["ShareNutritionLicenseLink"])).Append("\" target=\"_blank\" rel=\"noopener\">CC BY 4.0 <span class=\"visually-hidden\">").Append(Encode(text["OpensInNewTab"])).Append("</span></a>. ")
            .Append(Encode(text["ShareNutritionAdapted"])).Append("</p>\n</details>\n</section>\n");
    }

    private static void Fact(StringBuilder html, string name, string grams, SharePageText text) =>
        html.Append("<dt>").Append(Encode(name)).Append("</dt><dd>").Append(Encode(text["ShareNutritionAbout", grams + " g"])).Append("</dd>\n");

    private static void Chip(StringBuilder html, string iconPath, string word, string classes) =>
        html.Append("<li class=\"").Append(classes).Append("\"><svg class=\"label-icon\" width=\"20\" height=\"20\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path d=\"")
            .Append(iconPath).Append("\"/></svg> ").Append(Encode(word)).Append("</li>\n");

    // ` lang="en"` for text written in a language other than the page's (WCAG 3.1.2, Language of Parts), else nothing.
    // A recipe with no language gets none.
    private static string LangAttribute(string? written, string pageLanguage) =>
        RecipeLanguages.OtherThan(written, pageLanguage) is { } other ? $" lang=\"{other}\"" : "";

    // The names, units and number format of the lines follow the recipe's text: with a lang attribute, that is the recipe's
    // language, not the page's.
    private static void Ingredients(StringBuilder html, RecipeDetails recipe, SharePageText text, string lang)
    {
        var words = lang.Length == 0 ? text
            : recipe.Language == RecipeLanguages.Dutch ? SharePageText.Dutch : SharePageText.English;
        html.Append("<section aria-labelledby=\"ingredients-title\">\n<h2 id=\"ingredients-title\">")
            .Append(Encode(text["IngredientsTitle"])).Append("</h2>\n");
        foreach (var group in IngredientGroup.Of(recipe.Ingredients))
        {
            if (group.Section is not null)
            {
                html.Append("<h3").Append(lang).Append('>').Append(Encode(group.Section)).Append("</h3>\n");
            }

            html.Append("<ul class=\"ingredient-lines\">\n");
            foreach (var line in group.Lines)
            {
                html.Append("<li>");
                if (words.Amount(line.Amount, line.Unit) is { Length: > 0 } amount)
                {
                    html.Append("<strong class=\"amount\"").Append(lang).Append('>').Append(Encode(amount)).Append("</strong> ");
                }
                var name = Encode(IngredientText.Name(line.Ingredient, line.Amount, line.Unit, words.Language));
                html.Append(lang.Length == 0 ? name : $"<span{lang}>{name}</span>");
                if (!string.IsNullOrEmpty(line.Note))
                {
                    html.Append(", <span class=\"note\"").Append(lang).Append('>').Append(Encode(line.Note)).Append("</span>");
                }
                html.Append("</li>\n");
            }

            html.Append("</ul>\n");
        }

        html.Append("</section>\n");
    }

    private static void Steps(StringBuilder html, RecipeDetails recipe, SharePageText text, string lang)
    {
        if (recipe.Steps.Count == 0)
            return;

        html.Append("<section aria-labelledby=\"steps-title\">\n<h2 id=\"steps-title\">").Append(Encode(text["StepsTitle"])).Append("</h2>\n");
        // The shared page shows the recipe as written: the original's steps, with no variation loaded.
        var ordered = CookingSteps.Of(recipe.StepLayout, RecipeVariations.Apply(recipe, RecipeVariations.Original, text.Language).Steps);
        if (ordered.Grouped)
        {
            var prep = ordered.Steps.Take(ordered.PrepCount).ToArray();
            var cook = ordered.Steps.Skip(ordered.PrepCount).ToArray();
            if (prep.Length > 0)
            {
                StepList(html, text, text["Prep"], prep, start: 1, lang);
            }
            if (cook.Length > 0)
            {
                StepList(html, text, text["Cook"], cook, start: prep.Length + 1, lang);
            }
        }
        else
        {
            StepList(html, text, heading: null, ordered.Steps, start: 1, lang);
        }

        html.Append("</section>\n");
    }

    private static void StepList(StringBuilder html, SharePageText text, string? heading, IReadOnlyList<RecipeStep> steps, int start, string lang)
    {
        if (heading is not null)
        {
            html.Append("<h3>").Append(Encode(heading)).Append("</h3>\n");
        }

        html.Append("<ol class=\"step-list\" start=\"").Append(start).Append("\">\n");
        foreach (var step in steps)
        {
            // The duration is in the page's language, so the step's own text gets the lang, not the whole item.
            html.Append("<li>");
            if (lang.Length > 0)
            {
                html.Append("<span").Append(lang).Append('>').Append(Encode(step.Text)).Append("</span>");
            }
            else
            {
                html.Append(Encode(step.Text));
            }
            if (step.DurationMinutes is { } minutes)
            {
                html.Append(" <span class=\"note\">· ").Append(Encode(text.Minutes(minutes))).Append("</span>");
            }
            html.Append("</li>\n");
        }

        html.Append("</ol>\n");
    }

    // Every attribute value here is in double quotes, so these five characters are all that need encoding.
    // Not WebUtility.HtmlEncode: it writes letters such as "ë" and "·" as numbers.
    private static string Encode(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal);
}
