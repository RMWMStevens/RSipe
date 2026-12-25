using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.Client.Components;

/// <summary>The words of the week page and the add form that need a rule: a day's name, a count, the freeze note, the freshness note.</summary>
public static class WeekText
{
    /// <summary>The name of a day button in the meal form and the Cooked sheet: "Tue 15 Dec, Today". It starts with
    /// what the button shows.</summary>
    public static string DayChoice(IStringLocalizer<WeekStrings> words, DateOnly day, DateOnly today)
    {
        var date = ShortDay(day);
        var near = day == today ? "Today" : day == today.AddDays(1) ? "Tomorrow" : day == today.AddDays(-1) ? "Yesterday" : null;
        return near is null ? date : $"{date}, {words[near]}";
    }

    /// <summary>The line for a picked recipe that could not be opened: it is gone or a draft again, or the read failed.</summary>
    public static string PickFailed(ApiOutcome outcome, IStringLocalizer<WeekStrings> words, IStringLocalizer<Strings> text) =>
        outcome is ApiOutcome.Ok or ApiOutcome.NotFound or ApiOutcome.Forbidden ? words["NotAvailable"] : text["ListFailed"];

    /// <summary>"Tue 15 Dec".</summary>
    public static string ShortDay(DateOnly day) => day.ToString("ddd d MMM", CultureInfo.CurrentCulture);

    /// <summary>"Wed 16 Dec to Fri 18 Dec" or one day. A first day that is <paramref name="today"/> reads "Today".</summary>
    public static string Span(IStringLocalizer<WeekStrings> words, DateOnly from, DateOnly to, DateOnly? today)
    {
        var first = from == today ? words["Today"].Value : ShortDay(from);
        return to == from ? first : words["Range", first, ShortDay(to)].Value;
    }

    /// <summary>"Tue", for "cooked Tue".</summary>
    public static string Weekday(DateOnly day) => day.ToString("ddd", CultureInfo.CurrentCulture);

    /// <summary>"1 day" or "3 days".</summary>
    public static string Days(IStringLocalizer<WeekStrings> words, int days) => days == 1 ? words["DaysOne"] : words["DaysMany", days];

    /// <summary>"1 portion" or "4 portions".</summary>
    public static string Portions(IStringLocalizer<WeekStrings> words, int portions) => portions == 1 ? words["PortionsOne"] : words["PortionsMany", portions];

    /// <summary>"1 person" or "4 people".</summary>
    public static string People(IStringLocalizer<WeekStrings> words, int people) => people == 1 ? words["PeopleOne"] : words["PeopleMany", people];

    /// <summary>What a meal is for: its people for a recipe in people, else its servings ("24 pieces").</summary>
    public static string Amount(IStringLocalizer<WeekStrings> words, IStringLocalizer<Strings> text, WeekMeal meal, RecipeDetails? recipe) =>
        recipe is null or { YieldUnit: YieldUnit.People }
            ? People(words, meal.People)
            : RecipeText.ServingsText(text, recipe.YieldUnit, recipe.YieldAmount, meal.Servings);

    /// <summary>"Freeze right away: the part for Thu and Fri", with the portions of a recipe in people: "4 portions for Thu and Fri".</summary>
    public static string FreezeNote(IStringLocalizer<WeekStrings> words, WeekMeal meal, RecipeDetails? recipe)
    {
        var days = JoinDays(words, WeekFreeze.FrozenDays(meal));
        return recipe is { YieldUnit: YieldUnit.People }
            ? words["FreezeAmount", Portions(words, WeekFreeze.FrozenPortions(meal)), days]
            : words["Freeze", days];
    }

    /// <summary>"Buy fresh: salmon on Thu or later, spinach on Wed or later. Or freeze it."</summary>
    public static string FreshNote(IStringLocalizer<WeekStrings> words, IReadOnlyList<FreshWarning> warnings) =>
        words["FreshNote", string.Join(", ", warnings.Select(warning => words["FreshLine", warning.IngredientName, Weekday(warning.LatestBuyingDay)].Value))].Value;

    private static string JoinDays(IStringLocalizer<WeekStrings> words, IReadOnlyList<DateOnly> days) =>
        days.Count == 1
            ? Weekday(days[0])
            : words["JoinAnd", string.Join(", ", days.Take(days.Count - 1).Select(Weekday)), Weekday(days[^1])];
}
