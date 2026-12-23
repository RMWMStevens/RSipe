using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Ingredients;

/// <summary>The rules of the admin's add and change of an ingredient. The server refuses what breaks one, with the field's name.</summary>
public static class IngredientAdminRules
{
    /// <summary>Every allergen together: an allergens value with a bit outside it is not valid.</summary>
    public static Allergens AllAllergens { get; } = Enum.GetValues<Allergens>().Aggregate(Allergens.None, (all, one) => all | one);

    /// <summary>The most grams one piece may weigh.</summary>
    public const int GramsPerPieceMax = 2000;

    /// <summary>The fewest characters a NEVO search needs; a shorter query finds none.</summary>
    public const int NevoSearchMinLength = 2;

    /// <summary>The most foods a NEVO search answers with.</summary>
    public const int NevoSearchMax = 20;

    /// <summary>Returns the text trimmed, or <see langword="null"/> when it holds only white space.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// Returns the rules the save breaks. A name has at most <see cref="RecipeRules.IngredientNameMax"/> characters and no control
    /// character, a plural needs its name, an ingredient needs a name in one language at least, and the diet and the allergens
    /// come together (always, when <paramref name="labelsRequired"/>), and the grams per piece are above 0 and at most
    /// <see cref="GramsPerPieceMax"/>. Whether a name is taken, and whether a NEVO code exists, is for the server.
    /// </summary>
    public static IReadOnlyList<RuleError> Check(IngredientAdminSave save, bool labelsRequired)
    {
        var errors = new List<RuleError>();
        CheckName(errors, "nameNl", save.NameNl);
        CheckName(errors, "pluralNl", save.PluralNl);
        CheckName(errors, "nameEn", save.NameEn);
        CheckName(errors, "pluralEn", save.PluralEn);
        if (Clean(save.PluralNl) is not null && Clean(save.NameNl) is null)
        {
            errors.Add(new("nameNl", RecipeRule.Required));
        }
        if (Clean(save.PluralEn) is not null && Clean(save.NameEn) is null)
        {
            errors.Add(new("nameEn", RecipeRule.Required));
        }
        if (Clean(save.NameNl) is null && Clean(save.NameEn) is null)
        {
            errors.Add(new("name", RecipeRule.Required));
        }

        if (save.GramsPerPiece is { } grams && (grams <= 0 || grams > GramsPerPieceMax))
        {
            errors.Add(new("gramsPerPiece", RecipeRule.OutOfRange));
        }

        if (save.Diet is { } diet && !Enum.IsDefined(diet))
        {
            errors.Add(new("diet", RecipeRule.UnknownValue));
        }
        if (save.Allergens is { } allergens && (allergens & ~AllAllergens) != 0)
        {
            errors.Add(new("allergens", RecipeRule.UnknownValue));
        }
        if ((labelsRequired || save.Allergens is not null) && save.Diet is null)
        {
            errors.Add(new("diet", RecipeRule.Required));
        }
        if ((labelsRequired || save.Diet is not null) && save.Allergens is null)
        {
            errors.Add(new("allergens", RecipeRule.Required));
        }

        return errors;
    }

    private static void CheckName(List<RuleError> errors, string field, string? value)
    {
        if (Clean(value) is not { } text)
            return;

        if (text.Length > RecipeRules.IngredientNameMax)
        {
            errors.Add(new(field, RecipeRule.TooLong));
        }
        else if (text.Any(char.IsControl) || TextNormalizer.Normalize(text).Length == 0)
        {
            errors.Add(new(field, RecipeRule.ControlCharacters));
        }
    }
}
