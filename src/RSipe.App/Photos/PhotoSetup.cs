using Microsoft.Data.Sqlite;

namespace RSipe.App.Photos;

public static class PhotoSetup
{
    /// <summary>
    /// Registers the photo store, its actions and the daily sweep. The photo folder is the
    /// <c>Photos:Folder</c> setting, else <c>photos</c> next to the database file: inside the data
    /// folder on the server, so the app's sandbox needs no change.
    /// </summary>
    public static WebApplicationBuilder AddRSipePhotos(this WebApplicationBuilder builder, string connectionString)
    {
        var folder = builder.Configuration.GetSection("Photos")["Folder"];
        if (string.IsNullOrWhiteSpace(folder))
        {
            var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
            folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dataSource))!, "photos");
        }

        var full = Path.GetFullPath(folder);
        builder.Services.AddSingleton(new PhotoFiles(full));
        builder.Services.AddSingleton<FreeSpace>(() =>
        {
            Directory.CreateDirectory(full);
            return new DriveInfo(full).AvailableFreeSpace;
        });
        builder.Services.AddScoped<PhotoOrchestrator>();
        builder.Services.AddSingleton<PhotoSweepService>();
        builder.Services.AddHostedService(services => services.GetRequiredService<PhotoSweepService>());
        return builder;
    }
}
