using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;

namespace RSipe.App.Tests.Support;

/// <summary>The steps the import job tests share: an upload of synthetic photos or a pasted text, the job calls, and a wait for a read to end.</summary>
public static class ImportJobKit
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A text the parser reads: a name, an ingredient and a step.</summary>
    public const string ParsedText = "Parser soup\n500 g tomatoes\nCook everything.";

    /// <summary>A text the parser finds no ingredient and no step in: only a name.</summary>
    public const string UnparsedText = "Just a title";

    /// <summary>The body of an import of <paramref name="count"/> synthetic photos.</summary>
    public static byte[] Body(int count = 1) =>
        ImportPhotos.Pack([.. Enumerable.Range(0, count).Select(_ => (ReadOnlyMemory<byte>)PhotoKit.Large())]);

    public static ByteArrayContent Content(byte[] body, string contentType = ImportPhotos.BundleType)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return content;
    }

    public static Task<HttpResponseMessage> PostPhotosAsync(this HttpClient client, int count = 1, string? language = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, ImportPaths.Photo) { Content = Content(Body(count)) };
        if (language is not null)
        {
            request.Headers.Add("X-RSipe-Language", language);
        }

        return client.SendAsync(request, Token);
    }

    /// <summary>Posts photos, expects 202, and returns the job's id.</summary>
    public static async Task<int> StartJobAsync(this HttpClient client, int count = 1, string? language = null)
    {
        var response = await client.PostPhotosAsync(count, language);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ImportJobStarted, Token))!.Id;
    }

    /// <summary>Posts a pasted text, with the picked language (null for the automatic choice).</summary>
    public static Task<HttpResponseMessage> PostTextAsync(this HttpClient client, string text, string? language = null) =>
        client.PostAsync(
            ImportPaths.Text,
            new StringContent(JsonSerializer.Serialize(new TextImportRequest(text, language), RSipeJsonContext.Default.TextImportRequest), Encoding.UTF8, "application/json"),
            Token);

    /// <summary>Posts a pasted text, expects 202, and returns the job's id.</summary>
    public static async Task<int> StartTextJobAsync(this HttpClient client, string text, string? language = null)
    {
        var response = await client.PostTextAsync(text, language);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ImportJobStarted, Token))!.Id;
    }

    public static async Task<ImportJobSummary[]> JobsAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync(ImportPaths.Jobs, RSipeJsonContext.Default.ImportJobSummaryArray, Token))!;

    public static Task<HttpResponseMessage> JobAsync(this HttpClient client, int id) =>
        client.GetAsync(new Uri(string.Format(ImportPaths.Job, id), UriKind.Relative), Token);

    public static Task<HttpResponseMessage> RemoveJobAsync(this HttpClient client, int id) =>
        client.DeleteAsync(new Uri(string.Format(ImportPaths.Job, id), UriKind.Relative), Token);

    /// <summary>Waits until the read of the job has ended, and returns the job.</summary>
    public static async Task<ImportJobSummary> WaitForJobAsync(this HttpClient client, int id)
    {
        var start = DateTime.UtcNow;
        while (true)
        {
            var job = (await client.JobsAsync()).Single(row => row.Id == id);
            if (job.Status != ImportJobStatus.Reading)
                return job;

            if (DateTime.UtcNow - start > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"Job {id} still reads after 10 s.");

            await Task.Delay(20, Token);
        }
    }

    /// <summary>Waits until the condition holds.</summary>
    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        var start = DateTime.UtcNow;
        while (!condition())
        {
            if (DateTime.UtcNow - start > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"Waited 10 s for {what}.");

            await Task.Delay(20, Token);
        }
    }
}
