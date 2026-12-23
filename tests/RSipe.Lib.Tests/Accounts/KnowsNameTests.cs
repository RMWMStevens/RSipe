using RSipe.Lib.Accounts;

namespace RSipe.Lib.Tests.Accounts;

// The check question of the form to join. Every name here is made up.
public sealed class KnowsNameTests
{
    [Theory]
    [InlineData("Sam", "Sam Jansen")]
    [InlineData("Sam Jansen", "Jansen Sam")]
    [InlineData("Sam Jansen", "Sam Jansen de Vries")]
    [InlineData("Sam", "sam")]
    [InlineData("José", "jose")]
    [InlineData("José", "José")]
    [InlineData("Anne-Marie", "Anne Marie")]
    [InlineData("Sam2", "Sam2 Jansen")]
    public void Matches_StoredWordsAreAllTyped_True(string stored, string typed) =>
        Assert.True(KnowsName.Matches(stored, typed));

    [Theory]
    [InlineData("Sam Jansen", "Sam")]
    [InlineData("Sam", "Jansen")]
    [InlineData("Sam", "")]
    [InlineData("Sam", null)]
    [InlineData("", "Sam")]
    [InlineData(null, "Sam")]
    [InlineData("", "")]
    [InlineData("José", "Jos")]
    // A mark of another script (U+093E, a Devanagari vowel sign) stays inside its word: one word "ab\u093Ecd",
    // not the two words "ab" and "cd" the old split gave.
    [InlineData("ab\u093Ecd", "ab cd")]
    public void Matches_NotEveryStoredWordIsTyped_False(string? stored, string? typed) =>
        Assert.False(KnowsName.Matches(stored, typed));
}
