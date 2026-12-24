using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Qpi.Facade.DI;
using Qpi.Identity.DI;
using Qpi.Permissions.DI;
using Qpi.Tenants.DI;

namespace Qpi.MigrationsRunner;

/// <summary>
/// Brings the <c>qpi</c> database up to date: every module's migrations, then seed data.
/// The only place that changes the schema; the API never migrates at startup. Tests call it for each test database.
/// </summary>
public static class DatabaseSetup
{
    /// <summary>Applies all pending migrations, then seeds. Safe to run again: both steps are idempotent.</summary>
    /// <param name="connectionString">Connection string of the <c>qpi</c> database. It's created if it doesn't exist.</param>
    /// <param name="loggerFactory">Where progress is logged; nowhere if <c>null</c>.</param>
    /// <param name="ct">Cancels the run.</param>
    public static async Task RunAsync(string connectionString, ILoggerFactory? loggerFactory = null, CancellationToken ct = default)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Qpi"] = connectionString })
            .Build();

        // The same registrations as the API, so migrations and seeding use the modules' own DbContexts and services.
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(loggerFactory ?? NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(Logger<>))
            .AddSingleton(TimeProvider.System)
            .AddIdentityModule(configuration)
            .AddTenantsModule(configuration)
            .AddPermissionsModule(configuration)
            .AddFacade();

        await using var provider = services.BuildServiceProvider();
        var log = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseSetup));

        log.LogInformation("Migrating Identity");
        await provider.MigrateIdentityDatabaseAsync(ct);
        log.LogInformation("Migrating Tenants");
        await provider.MigrateTenantsDatabaseAsync(ct);
        log.LogInformation("Migrating Permissions");
        await provider.MigratePermissionsDatabaseAsync(ct);

        log.LogInformation("Seeding the permission catalogue");
        await provider.SeedPermissionCatalogueAsync(ct);

        log.LogInformation("Database is up to date");
    }
}
