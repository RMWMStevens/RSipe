namespace RSipe.Client.Services;

/// <summary>The bytes of the photos that wait, which stay in the browser. A test uses a fake one.</summary>
public interface IPhotoFiles
{
    /// <summary>Keeps the picked photo under <paramref name="key"/>. False when the browser refuses.</summary>
    Task<bool> KeepAsync(string handle, string key);

    /// <summary>A kept photo as a picked one, with the address of its preview, or <see langword="null"/> when there is none.</summary>
    Task<(string Handle, string PreviewUrl)?> RestoreAsync(string key);

    /// <summary>Deletes the kept photo, or every kept photo for an empty key.</summary>
    Task DiscardAsync(string key);

    /// <summary>Sends a restored photo to the address: <see cref="PhotoScript.UploadAsync"/>.</summary>
    Task<string> UploadAsync(string handle, string url);

    /// <summary>Frees a restored photo and its preview. The kept one stays.</summary>
    void Release(string handle);
}

/// <summary>js/photo.js, which loads on the first use.</summary>
public sealed class BrowserPhotoFiles : IPhotoFiles
{
    public async Task<bool> KeepAsync(string handle, string key)
    {
        await PhotoScript.LoadAsync();
        return await PhotoScript.KeepAsync(handle, key);
    }

    public async Task<(string Handle, string PreviewUrl)?> RestoreAsync(string key)
    {
        await PhotoScript.LoadAsync();
        return (await PhotoScript.RestoreAsync(key)).Split('\t') is [var handle, var url] ? (handle, url) : null;
    }

    public async Task DiscardAsync(string key)
    {
        await PhotoScript.LoadAsync();
        await PhotoScript.DiscardAsync(key);
    }

    public Task<string> UploadAsync(string handle, string url) => PhotoScript.UploadAsync(handle, url);

    public void Release(string handle)
    {
        if (OperatingSystem.IsBrowser())
        {
            PhotoScript.Release(handle);
        }
    }
}
