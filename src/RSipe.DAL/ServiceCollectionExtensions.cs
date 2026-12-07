using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace RSipe.DAL;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="RSipeDbContext"/> on SQLite. The app never migrates the database
    /// itself: the migration bundle does that during the deploy.
    /// </summary>
    public static IServiceCollection AddRSipeDatabase(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return services.AddDbContext<RSipeDbContext>(options => options.UseSqlite(connectionString));
    }
}
