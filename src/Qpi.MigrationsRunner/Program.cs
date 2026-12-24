using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Qpi.MigrationsRunner;

/// <summary>
/// Applies every module's migrations and the seed data to the <c>qpi</c> database, then exits.
/// Run it before starting the API: locally, and as a one-off task in each deployment.
/// Connection string: <c>ConnectionStrings:Qpi</c>, from the API's appsettings files, the environment
/// (<c>ConnectionStrings__Qpi</c>) or the arguments (<c>--ConnectionStrings:Qpi=...</c>).
/// </summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,  // the settings files are copied next to the runner
        });

        // Local secrets: git-ignored, never committed. Development only, as in the API.
        if (builder.Environment.IsDevelopment())
            builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);

        using var host = builder.Build();
        var loggers = host.Services.GetRequiredService<ILoggerFactory>();
        var log = loggers.CreateLogger(typeof(Program));

        var connectionString = builder.Configuration.GetConnectionString("Qpi");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            log.LogError("Connection string 'Qpi' is missing. Set ConnectionStrings:Qpi in settings, ConnectionStrings__Qpi in the environment, or pass --ConnectionStrings:Qpi=...");
            return 1;
        }

        try
        {
            await DatabaseSetup.RunAsync(connectionString, loggers);
            return 0;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Migrating the database failed");
            return 1;
        }
    }
}
