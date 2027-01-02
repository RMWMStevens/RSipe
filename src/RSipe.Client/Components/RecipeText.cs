using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.AtHome;
using RSipe.Lib.Globalization;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using RSipe.Lib.Timers;
using RSipe.Lib.Translation;

namespace RSipe.Client.Components;

/// <summary>The recipe words the screens share, in the app's language.</summary>
public static class RecipeText
{
    // Enough to find the bit in the field, and short enough for a phone screen.
    private const int ContactBitMax = 40;

    /// <summary>The app's language: "nl" or "en", as AppCulture set it.</summary>
    public static string Language => CultureInfo.CurrentUICulture.Name == "nl" ? "nl" : "en";

    /// <summary>
    /// The <c>lang</c> value for text written in <paramref name="written"/> (WCAG 3.1.2, Language of Parts): that language
    /// when it is not the app's, else <see langword="null"/>. Also <see langword="null"/> for a recipe with no language.
    /// </summary>
    public static string? LangFor(string? written) => RecipeLanguages.OtherThan(written, Language);

    /// <summary>
    /// The <c>lang</c> value for the text of a recipe on screen. A translated copy is in the app's language, so it gets none.
    /// The original (<paramref name="shown"/> is <paramref name="source"/>) is in the language its author wrote it in.
    /// <see langword="null"/> while the page has no recipe yet.
    /// </summary>
    public static string? LangOf(RecipeDetails? source, RecipeDetails? shown) =>
        source is not null && ReferenceEquals(source, shown) ? LangFor(source.Language) : null;

    /// <summary>
    /// The <c>lang</c> value for one name. A name that is still the original's is in the language it was written in.
    /// A name that differs from the original is its translation, in the app's language.
    /// </summary>
    public static string? NameLang(string shown, string? original, string? written) => shown == original ? LangFor(written) : null;

    /// <summary>
    /// The <c>lang</c> value for the own text of the picked variation (its name and its own steps). A contributed variation
    /// has the language its maker wrote it in, so it follows <see cref="NameLang"/>. The recipe's own variations are
    /// in the recipe's language: <see cref="LangOf"/>.
    /// </summary>
    public static string? VariationLang(RecipeDetails? source, RecipeDetails? shown, int number)
    {
        if (source is null || shown is null)
        {
            return null;
        }

        if (number < 0 && shown.ContributedVariations.FirstOrDefault(contributed => contributed.Number == number) is { } picked)
            return ContributedNameLang(source, picked);

        return LangOf(source, shown);
    }

    /// <summary>
    /// The <c>lang</c> value for the name of variation <paramref name="number"/> as a list of variations shows it: the
    /// author's is matched by its place and follows <see cref="NameLang"/>, a contributed one by its number.
    /// </summary>
    public static string? VariationNameLang(RecipeDetails source, RecipeDetails shown, int number)
    {
        if (number >= 1 && number <= shown.Variations.Count && number <= source.Variations.Count)
            return NameLang(shown.Variations[number - 1].Name, source.Variations[number - 1].Name, source.Language);

        return number < 0 && shown.ContributedVariations.FirstOrDefault(contributed => contributed.Number == number) is { } found
            ? ContributedNameLang(source, found)
            : null;
    }

    /// <summary>The <c>lang</c> value for the name of a contributed variation: the one the recipe's original holds, matched by id.</summary>
    public static string? ContributedNameLang(RecipeDetails source, ContributedVariation shown) =>
        source.ContributedVariations.FirstOrDefault(original => original.Id == shown.Id) is { } found
            ? NameLang(shown.Variation.Name, found.Variation.Name, found.Language)
            : null;

    public static string Type(IStringLocalizer<Strings> text, RecipeTypes type) => text[$"Type{type}"];

    /// <summary>"Breakfast, Lunch", most common type first.</summary>
    public static string Types(IStringLocalizer<Strings> text, RecipeTypes types) => RecipeWords.Types(Words(text), types);

    public static string Season(IStringLocalizer<Strings> text, RecipeSeasons season) => text[$"Season{season}"];

    /// <summary>"Summer, Christmas", the seasons first.</summary>
    public static string Seasons(IStringLocalizer<Strings> text, RecipeSeasons seasons) => RecipeWords.Seasons(Words(text), seasons);

    /// <summary>"Easy" or "Fancy".</summary>
    public static string Style(IStringLocalizer<Strings> text, RecipeStyle style) => text[$"Style{style}"];

    /// <summary>"Not spicy", "Mild", "Medium" or "Hot".</summary>
    public static string Spice(IStringLocalizer<Strings> text, RecipeSpice spice) => text[$"Spice{spice}"];

    /// <summary>The style picks of the editor and the filter, each with the word its chip shows.</summary>
    public static IReadOnlyList<(RecipeStyle Value, string Label)> StyleOptions(IStringLocalizer<Strings> text) =>
        [(RecipeStyle.Easy, Style(text, RecipeStyle.Easy)), (RecipeStyle.Fancy, Style(text, RecipeStyle.Fancy))];

    /// <summary>The spice levels of the editor, each with the word its chip shows.</summary>
    public static IReadOnlyList<(RecipeSpice Value, string Label)> SpiceOptions(IStringLocalizer<Strings> text) =>
        [
            (RecipeSpice.NotSpicy, Spice(text, RecipeSpice.NotSpicy)),
            (RecipeSpice.Mild, Spice(text, RecipeSpice.Mild)),
            (RecipeSpice.Medium, Spice(text, RecipeSpice.Medium)),
            (RecipeSpice.Hot, Spice(text, RecipeSpice.Hot)),
        ];

    /// <summary>The "at most" picks of the filter and the food rules: <see cref="SpiceOptions"/> without Hot, which would be no limit.</summary>
    public static IReadOnlyList<(RecipeSpice Value, string Label)> SpiceMaxOptions(IStringLocalizer<Strings> text) =>
        [.. SpiceOptions(text).Where(option => option.Value != RecipeSpice.Hot)];

    /// <summary>"a", "a and b", "a, b and c": a list as a sentence reads it, with the conjunction of the language.</summary>
    public static string List(IStringLocalizer<Strings> text, IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : $"{string.Join(", ", items.SkipLast(1))} {text["ListAnd"]} {items[^1]}";

    // The lookup the shared recipe words (RecipeWords, also used by the share page) take.
    private static Func<string, string> Words(IStringLocalizer<Strings> text) => key => text[key];

    /// <summary>
    /// The line under a recipe's name in a list: the time, the types, and the author of another member's recipe. Your own
    /// recipes and drafts have no name.
    /// </summary>
    public static string CardMeta(IStringLocalizer<Strings> text, RecipeSummary recipe)
    {
        var details = CardDetails(text, recipe);
        if (recipe.ReadyInMinutes is not { } minutes)
            return details;

        return details.Length == 0 ? Minutes(text, minutes) : $"{Minutes(text, minutes)} · {details}";
    }

    /// <summary>The types and author under a wide row's name; the rating and ready-in time have their own columns.</summary>
    public static string CardDetails(IStringLocalizer<Strings> text, RecipeSummary recipe)
    {
        var parts = new List<string>(2);
        if (recipe.Types != RecipeTypes.None)
        {
            parts.Add(Types(text, recipe.Types));
        }
        if (!recipe.IsMine)
        {
            parts.Add(Author(text, recipe.AuthorName));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The author's name, or "former member" for someone who left.</summary>
    public static string Author(IStringLocalizer<Strings> text, string? authorName) =>
        string.IsNullOrEmpty(authorName) ? text["FormerMember"] : authorName;

    /// <summary>
    /// Returns who corrected the translation, for the line under a translated recipe: at most two names, then "and n others".
    /// A null name is a member who left. Null when nobody corrected a text.
    /// </summary>
    public static string? ImprovedBy(IStringLocalizer<Strings> text, string?[] names)
    {
        if (names.Length == 0)
            return null;
        var first = Author(text, names[0]);
        if (names.Length == 1)
            return text["TranslationImprovedByOne", first];
        var second = Author(text, names[1]);
        return names.Length switch
        {
            2 => text["TranslationImprovedByTwo", first, second],
            3 => text["TranslationImprovedByOneMore", first, second],
            _ => text["TranslationImprovedByMore", first, second, names.Length - 2],
        };
    }

    /// <summary>
    /// Returns the language a published recipe is not written in, when it has a translation into it and the member is its
    /// author or the <paramref name="admin"/>, else null. Pass the recipe as the API sent it: a translated copy holds no
    /// translations.
    /// </summary>
    public static string? TranslationLanguageOf(RecipeDetails? source, bool admin) =>
        source is { IsDraft: false } && (source.IsMine || admin)
            && TextLanguages.Parse(source.Language)?.Target().Code() is { } other
            && source.IsTranslatedFor(other)
                ? other
                : null;

    public static string Minutes(IStringLocalizer<Strings> text, int minutes) => text["Minutes", minutes];

    /// <summary>A ready-in time of the slider: "45 min", "1 h 15 min", "5 h", "2 days".</summary>
    public static string ReadyTime(IStringLocalizer<Strings> text, int minutes)
    {
        const int Hour = 60;
        const int Day = 24 * Hour;
        if (minutes < Hour)
            return Minutes(text, minutes);
        if (minutes >= 2 * Day && minutes % Day == 0)
            return text["ReadyDays", minutes / Day];
        return minutes % Hour == 0 ? text["ReadyHours", minutes / Hour] : text["ReadyHoursMinutes", minutes / Hour, minutes % Hour];
    }

    /// <summary>
    /// The ready-in range as words: "Any time", "Up to 45 min" (only a longest time), "At least 1 h" (only a
    /// shortest time), "15 min to 45 min", or "Exactly 30 min" when both are the same.
    /// </summary>
    public static string ReadyRange(IStringLocalizer<Strings> text, int? shortest, int? longest) => (shortest, longest) switch
    {
        (null, null) => text["ReadyAny"],
        (null, { } max) => text["ReadyUpTo", ReadyTime(text, max)],
        ({ } min, null) => text["ReadyAtLeast", ReadyTime(text, min)],
        ({ } min, { } max) when min == max => text["ReadyExactly", ReadyTime(text, min)],
        ({ } min, { } max) => text["ReadyBetween", ReadyTime(text, min), ReadyTime(text, max)],
    };

    /// <summary>A timer's state in a row: the time left, "5:00 · Paused", or "Done".</summary>
    public static string TimerRowState(IStringLocalizer<Strings> text, StepTimer timer, DateTimeOffset now) => timer.State switch
    {
        TimerState.Done => TimerDone(text, timer.EndedAgo(now)),
        TimerState.Paused => $"{TimerFormat.Countdown(timer.LeftAt(now))} · {text["TimerPaused"]}",
        _ => TimerFormat.Countdown(timer.LeftAt(now)),
    };

    /// <summary>A step timer that ended: "Done", or "Done, 5 min ago" when it ended a minute or more ago.</summary>
    public static string TimerDone(IStringLocalizer<Strings> text, TimeSpan endedAgo) => TimerFormat.Ago(endedAgo) switch
    {
        (AgoUnit.Minutes, var minutes) => text["TimerDoneMinutesAgo", minutes],
        (AgoUnit.Hours, var hours) => text["TimerDoneHoursAgo", hours],
        _ => text["TimerDone"],
    };

    /// <summary>"4 people", "1 tin", "24 pieces".</summary>
    public static string Yield(IStringLocalizer<Strings> text, int amount, YieldUnit unit) =>
        RecipeWords.Yield(Words(text), CultureInfo.CurrentCulture, amount, unit);

    public static string YieldUnitName(IStringLocalizer<Strings> text, YieldUnit unit, int amount) =>
        RecipeWords.YieldUnitName(Words(text), unit, amount);

    /// <summary>The plural name of what the stepper counts: "people", "batches".</summary>
    public static string UnitNameMany(IStringLocalizer<Strings> text, YieldUnit unit) =>
        ServingRules.InBatches(unit) ? text["BatchMany"] : YieldUnitName(text, unit, 2);

    /// <summary>"½ batch", "1 batch", "2 batches".</summary>
    public static string Batches(IStringLocalizer<Strings> text, decimal batches) =>
        $"{AmountText.Format(batches, Unit.None, CultureInfo.CurrentCulture)} {BatchName(text, batches)}";

    // "batch" for ½ and 1, "batches" above.
    private static string BatchName(IStringLocalizer<Strings> text, decimal batches) => text[batches > 1 ? "BatchMany" : "BatchOne"];

    /// <summary>
    /// The pieces that <paramref name="servings"/> are: "50 pieces", and "about 12 pieces" for half a batch of 25
    /// (rounded down). Empty when it is under one piece.
    /// </summary>
    public static string Pieces(IStringLocalizer<Strings> text, decimal servings)
    {
        var whole = decimal.Floor(servings);
        if (whole < 1)
            return "";

        var pieces = Yield(text, (int)whole, YieldUnit.Pieces);
        return whole == servings ? pieces : text["PiecesAbout", pieces];
    }

    /// <summary>
    /// What a shopping list entry says next to its recipe: the variation's name, then "with swaps" when a swap was made ("Vegan, with swaps").
    /// <see langword="null"/> for the original with no swap.
    /// </summary>
    public static string? VariationAndSwaps(IStringLocalizer<Strings> text, AppliedRecipe applied)
    {
        var parts = new List<string>();
        if (applied.VariationName is { } variation)
        {
            parts.Add(variation);
        }
        if (applied.SwapsMade.Count > 0)
        {
            parts.Add(text["ShoppingWithSwaps"]);
        }

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The servings as the cook counts them: "2 batches" for a recipe in batches, else "6 people".</summary>
    public static string ServingsText(IStringLocalizer<Strings> text, YieldUnit unit, int recipeYield, decimal servings) =>
        ServingRules.InBatches(unit)
            ? Batches(text, ServingRules.BatchesOf(servings, recipeYield))
            : Yield(text, (int)decimal.Round(servings), unit);

    /// <summary>The same with the pieces for a recipe in batches: "2 batches (50 pieces)", "6 people".</summary>
    public static string ServingsWithPieces(IStringLocalizer<Strings> text, YieldUnit unit, int recipeYield, decimal servings)
    {
        var servingsText = ServingsText(text, unit, recipeYield, servings);
        var pieces = ServingRules.InBatches(unit) ? Pieces(text, servings) : "";
        return pieces.Length == 0 ? servingsText : $"{servingsText} ({pieces})";
    }

    /// <summary>The words after the stepper's field: "people", "batch · about 12 pieces".</summary>
    public static string StepperUnit(IStringLocalizer<Strings> text, YieldUnit unit, int recipeYield, decimal servings)
    {
        if (!ServingRules.InBatches(unit))
            return YieldUnitName(text, unit, (int)decimal.Round(servings));

        var batches = ServingRules.BatchesOf(servings, recipeYield);
        var pieces = Pieces(text, servings);
        var name = BatchName(text, batches);
        return pieces.Length == 0 ? name : $"{name} · {pieces}";
    }

    /// <summary>What the stepper's field shows: "½" or "2" for batches, else the whole number.</summary>
    public static string StepperField(YieldUnit unit, int recipeYield, decimal servings)
    {
        if (!ServingRules.InBatches(unit))
            return decimal.Round(servings).ToString("0", CultureInfo.InvariantCulture);

        return AmountText.Format(ServingRules.BatchesOf(servings, recipeYield), Unit.None, CultureInfo.InvariantCulture);
    }

    /// <summary>The unit after an amount: "g", "el", "snufjes"; empty for pieces and no unit.</summary>
    public static string UnitAfter(IStringLocalizer<Strings> text, Unit unit, decimal? amount) =>
        RecipeWords.UnitAfter(Words(text), unit, amount);

    /// <summary>The unit's name in the editor's unit list: "g", "tbsp", "pieces", "no unit".</summary>
    public static string UnitChoice(IStringLocalizer<Strings> text, Unit unit) => text[$"UnitChoice{unit}"];

    /// <summary>The amount and unit of a line, such as "4½ el", or empty for a line without an amount.</summary>
    public static string Amount(IStringLocalizer<Strings> text, decimal? amount, Unit unit) =>
        RecipeWords.Amount(Words(text), CultureInfo.CurrentCulture, amount, unit);

    /// <summary>The same in the language of a recipe line (<see cref="LineLanguages"/>), with its unit words and number format.</summary>
    public static string Amount(IStringLocalizer<Strings> text, decimal? amount, Unit unit, string language) =>
        language == Language ? Amount(text, amount, unit) : RecipeWords.Amount(language, amount, unit);

    /// <summary>The query of a recipe's address at a variation: <c>?variation=2</c> (or <c>?variation=-12</c> for a contributed one), and none for the original.</summary>
    public static string VariationQuery(int variation) =>
        variation == RecipeVariations.Original ? "" : $"?variation={variation.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>The <c>from</c> value of a recipe's address when it names a page Back goes to, else <see langword="null"/>.</summary>
    public static string? KnownFrom(string? from) =>
        from is "find" or "offers" or "at-home" or "statistics" or "week" or "shopping" or "ingredients" ? from : null;

    /// <summary>The address of the page a <see cref="KnownFrom"/> value names; the start screen (empty) without one.</summary>
    public static string PageOf(string? from) => from == "at-home" ? "week/at-home" : from ?? "";

    /// <summary>True when the way back to the page of a <see cref="KnownFrom"/> value counts that page with any query: a week plan of one group.</summary>
    public static bool BackToAnyQuery(string? from) => from == "week";

    /// <summary>Adds <c>from={from}</c> to a recipe address's <paramref name="query"/> when the member came from that page, so Back goes there again.</summary>
    public static string WithFrom(string query, string? from) =>
        from is null ? query : query.Length == 0 ? $"?from={from}" : $"{query}&from={from}";

    /// <summary>The number in the <c>variation</c> value of a recipe's address, or <see langword="null"/> when there is none or it is not a number.</summary>
    public static int? VariationNumber(string? text) => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>The name a variation shows in the editor: its own, or the <c>VariationUnnamed</c> text while it has none.</summary>
    public static string VariationName(IStringLocalizer<Strings> text, string name) => name.Trim().Length > 0 ? name : text["VariationUnnamed"];

    /// <summary>The word for a variation's code: "Vegan", "Spicy", "Other".</summary>
    public static string CodeName(IStringLocalizer<Strings> text, VariationCode code) => text[$"Code{code}"];

    /// <summary>The name a timer shows: the recipe's, and the variation's after it, so the timers bar tells them apart.</summary>
    public static string TimerName(string recipe, string? variation) => variation is null ? recipe : $"{recipe} ({variation})";

    /// <summary>The ingredient's name in the app's language, as the app's own lines name it.</summary>
    public static string IngredientName(IngredientName ingredient, decimal? amount, Unit unit) =>
        IngredientName(ingredient, amount, unit, Language);

    /// <summary>The ingredient's name in the language of a recipe line (<see cref="LineLanguages"/>).</summary>
    public static string IngredientName(IngredientName ingredient, decimal? amount, Unit unit, string language) =>
        IngredientText.Name(ingredient, amount, unit, language);

    /// <summary>The name of an At home item: the ingredient's name in the app's language, or the typed ready-to-eat name.</summary>
    public static string Name(AtHomeItem item) =>
        item.Ingredient is { } ingredient ? IngredientName(ingredient, null, Unit.None) : item.Name ?? "";

    /// <summary>
    /// The offer lines of the ingredients the shown recipe has, each named in the app's language, also when the
    /// ingredients list is in the recipe's. A recipe with an edit that still waits can lack an ingredient the server's recipe has.
    /// </summary>
    public static (RecipeOfferLine Offer, string Name)[] ShownOffers(RecipeOffersResponse? offers, RecipeDetails recipe) =>
    [
        .. from offer in offers?.Lines ?? []
           let found = recipe.Ingredients.FirstOrDefault(line => line.Ingredient.Id == offer.IngredientId)
           where found is not null
           select (offer, IngredientName(found.Ingredient, found.Amount, found.Unit)),
    ];

    /// <summary>The deal of an offer line as words: the loyalty program, or the multi-buy, or none.</summary>
    public static string? DealText(IStringLocalizer<OffersStrings> text, RecipeOfferLine line)
    {
        if (line.LoyaltyProgram is { } program)
        {
            return text["DealLoyalty", program];
        }

        if (line.MultiBuyQuantity is > 1 && line.MultiBuyPrice is { } price)
        {
            return text["DealMultiBuy", line.MultiBuyQuantity, AppCultures.Money(price)];
        }

        return null;
    }

    /// <summary>
    /// Why the server did not take the save that <paramref name="kept"/> holds, or <see langword="null"/> when nothing was
    /// refused. In the editor a recipe changed on another device has its own notice, with a button.
    /// </summary>
    public static string? NotSent(IStringLocalizer<Strings> text, DeviceRecipe? kept) => kept?.Problem switch
    {
        DeviceProblem.Refused => text["NotSentRefused", string.Join(" ", kept.Errors.Select(error => Rule(text, error)).Distinct())],
        DeviceProblem.TooLarge => TooBig(text),
        DeviceProblem.Changed => text["NotSentChanged"],
        DeviceProblem.Gone => text["NotSentGone"],
        _ => null,
    };

    /// <summary>The message at the top of the editor for a recipe over the size budget, also for a 413 answer.</summary>
    public static string TooBig(IStringLocalizer<Strings> text) => text["RuleTooBig"];

    /// <summary>
    /// Returns <paramref name="errors"/> without the size rule, which is about the whole recipe and not a field: it shows as
    /// <see cref="TooBig"/> at the top of the page. <paramref name="tooBig"/> says whether it was there.
    /// </summary>
    public static IReadOnlyList<RuleError> WithoutTooBig(IReadOnlyList<RuleError> errors, out bool tooBig)
    {
        tooBig = errors.Any(error => error.Rule == RecipeRule.TooBig);
        return tooBig ? [.. errors.Where(error => error.Rule != RecipeRule.TooBig)] : errors;
    }

    /// <summary>The text for a broken rule, for the field it names.</summary>
    public static string Rule(IStringLocalizer<Strings> text, RuleError error)
    {
        var field = error.Field[(error.Field.LastIndexOf('.') + 1)..];
        return (error.Rule, field) switch
        {
            (RecipeRule.Required, "sourceLink") => text["RuleLinkRequired"],
            (RecipeRule.Required, "ingredient") => text["RuleIngredientRequired"],
            (RecipeRule.Required, _) => text["RuleRequired"],
            (RecipeRule.TooLong, _) => text["RuleTooLong"],
            (RecipeRule.ControlCharacters, _) => text["RuleOneLine"],
            (RecipeRule.LinkNotWeb, _) => text["RuleLinkNotWeb"],
            (RecipeRule.LinkInText, _) => Contact(text, "RuleLinkInText", error.Bit),
            (RecipeRule.EmailInText, _) => Contact(text, "RuleEmailInText", error.Bit),
            (RecipeRule.PhoneInText, _) => Contact(text, "RulePhoneInText", error.Bit),
            (RecipeRule.NotANumber, "amount") => text["RuleAmountNotANumber"],
            (RecipeRule.NotANumber, _) => text["RuleWholeNumber"],
            (RecipeRule.OutOfRange, "amount" or "packAmount") => text["RuleAmountRange", RecipeRules.AmountMax.ToString(CultureInfo.CurrentCulture)],
            (RecipeRule.OutOfRange, "yieldAmount") => text["RuleRange", RecipeRules.YieldMin, RecipeRules.YieldMax],
            (RecipeRule.OutOfRange, "durationMinutes") => text["RuleMinutesRange", RecipeRules.StepMinutesMax],
            (RecipeRule.OutOfRange, "readyInMinutes") => text["RuleMinutesRange", RecipeRules.ReadyInMax],
            (RecipeRule.TooMany, "variations") => text["RuleTooManyVariations", RecipeRules.VariationsMax],
            (RecipeRule.TooMany, "changes") => text["RuleTooManyChanges", RecipeRules.VariationChangesMax],
            (RecipeRule.NotUnique, "fromLine") => text["RuleVariationLineTwice"],
            (RecipeRule.NotUnique, "replacesStep") => text["RuleVariationStepTwice"],
            (RecipeRule.NotUnique, _) => text["RuleVariationNameTaken"],
            (RecipeRule.NeedsChange, _) => text["RuleVariationNeedsChange"],
            (RecipeRule.TooMany, "ingredients") => text["RuleTooManyIngredients", RecipeRules.IngredientsMax],
            (RecipeRule.TooMany, _) => text["RuleTooManySteps", RecipeRules.StepsMax],
            (RecipeRule.NeedsType, _) => text["RuleNeedsType"],
            (RecipeRule.NeedsIngredient, _) => text["RuleNeedsIngredient"],
            (RecipeRule.NeedsStep, _) => text["RuleNeedsStep"],
            (RecipeRule.HasGap, "ingredient") => text["RuleGapIngredient"],
            (RecipeRule.HasGap, _) => text["RuleGap"],
            (RecipeRule.TooBig, _) => TooBig(text),
            _ => text["RuleUnknownValue"],
        };
    }

    /// <summary>
    /// The text for a broken rule of a field that is not a recipe's, such as a group's name: the same as
    /// <see cref="Rule"/>, but a link's message does not send the member to a source link.
    /// </summary>
    public static string RuleOutsideRecipe(IStringLocalizer<Strings> text, RuleError error) =>
        error.Rule == RecipeRule.LinkInText ? Contact(text, "RuleNoLinkHere", error.Bit) : Rule(text, error);

    // The message for a link, email address or phone number names the bit to take out. A refusal from the server
    // alone carries no bit.
    private static LocalizedString Contact(IStringLocalizer<Strings> text, string key, string? bit) =>
        bit is null ? text[key] : text[key + "Bit", TextCut.Shorten(bit, ContactBitMax)];
}
