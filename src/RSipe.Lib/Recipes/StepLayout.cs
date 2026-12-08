namespace RSipe.Lib.Recipes;

/// <summary>How the steps show: prep first in two lists, or prep while cooking in one list.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum StepLayout
{
    PrepFirst = 0,
    OneList = 1,
}
