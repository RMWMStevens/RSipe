using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>The kept photos in memory, which records each upload. <see cref="Answer"/> is what an upload gets.</summary>
internal sealed class FakePhotoFiles : IPhotoFiles
{
    /// <summary>The keys whose bytes are kept.</summary>
    public HashSet<string> Kept { get; } = [];

    public List<string> Uploaded { get; } = [];

    /// <summary>The browser's answer to an upload: the status, a tab and the body.</summary>
    public string Answer { get; set; } = "200\t{\"name\":\"new.avif\",\"width\":800,\"height\":600,\"smallWidth\":400,\"smallHeight\":300}";

    /// <summary>True when the browser refuses to keep a photo.</summary>
    public bool Refuses { get; set; }

    public Task<bool> KeepAsync(string handle, string key)
    {
        if (!Refuses)
        {
            Kept.Add(key);
        }

        return Task.FromResult(!Refuses);
    }

    public Task<(string Handle, string PreviewUrl)?> RestoreAsync(string key) =>
        Task.FromResult<(string, string)?>(Kept.Contains(key) ? (key, $"blob:{key}") : null);

    public Task DiscardAsync(string key)
    {
        if (key.Length == 0)
        {
            Kept.Clear();
        }
        else
        {
            Kept.Remove(key);
        }

        return Task.CompletedTask;
    }

    public Task<string> UploadAsync(string handle, string url)
    {
        Uploaded.Add(url);
        return Task.FromResult(Answer);
    }

    public void Release(string handle)
    {
    }
}
