using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>The offline recipe copies in memory, in place of IndexedDB. <see cref="Failing"/> makes every call throw, as a full disk or a private window does.</summary>
internal sealed class FakeRecipeCopies : IRecipeCopyBackend
{
    private readonly Dictionary<int, (int Version, bool Translated, int Format, string Json)> _copies = [];

    public bool Failing { get; set; }

    public IReadOnlyCollection<int> Ids => [.. _copies.Keys.Order()];

    public int Calls { get; private set; }

    /// <summary>The error reports the store sent.</summary>
    public List<string> Reports { get; } = [];

    public void Report(string message, string? stack) => Reports.Add(message);

    public Task<string> ListAsync() =>
        Run(() => string.Join('\n', _copies.Select(copy => $"{copy.Key}\t{copy.Value.Version}\t{(copy.Value.Translated ? 1 : 0)}\t{copy.Value.Format}")));

    public Task<string?> GetAsync(int id) => Run(() => _copies.TryGetValue(id, out var copy) ? copy.Json : null);

    public Task PutAsync(int id, int version, bool translated, int format, string json) =>
        Run(() => _copies[id] = (version, translated, format, json));

    public Task RemoveAsync(int id) => Run(() => _copies.Remove(id));

    public Task ClearAsync() => Run(_copies.Clear);

    private Task Run(Action action) => Run(() =>
    {
        action();
        return true;
    });

    private Task<T> Run<T>(Func<T> func)
    {
        Calls++;
        return Failing ? Task.FromException<T>(new InvalidOperationException("The browser refuses to store.")) : Task.FromResult(func());
    }
}
