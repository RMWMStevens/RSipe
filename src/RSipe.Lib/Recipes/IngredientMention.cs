namespace RSipe.Lib.Recipes;

/// <summary>Where a step text names an ingredient: the characters of the original text, and the ingredient's key.</summary>
public readonly record struct IngredientMention(int Start, int Length, string Key)
{
    public int End => Start + Length;
}
