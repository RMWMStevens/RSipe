using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The group words the group pages share, in the app's language.</summary>
public static class GroupText
{
    /// <summary>
    /// The message under the name field for a refused name. <paramref name="broken"/> is the rule it breaks, from the
    /// client's own check or the server's answer, or <see langword="null"/> when the answer named none.
    /// </summary>
    public static string NameError(IStringLocalizer<Strings> text, RuleError? broken) =>
        broken is { Rule: RecipeRule.ControlCharacters or RecipeRule.LinkInText or RecipeRule.EmailInText or RecipeRule.PhoneInText }
            ? RecipeText.RuleOutsideRecipe(text, broken)
            : text["GroupNameInvalid", GroupRules.NameMax];
}
