using RSipe.Lib.Offers;

namespace RSipe.App.Tests.Support;

/// <summary>A logo source that answers from a table, per Commons file name, and counts its calls.</summary>
public sealed class FakeLogoSource : ILogoSource
{
    public Dictionary<string, LogoAnswer> Answers { get; } = new();

    public List<string> Calls { get; } = [];

    public Task<LogoAnswer> GetLogoAsync(string fileName, CancellationToken cancellationToken)
    {
        Calls.Add(fileName);
        return Task.FromResult(Answers.TryGetValue(fileName, out var answer) ? answer : LogoAnswer.Failed);
    }
}
