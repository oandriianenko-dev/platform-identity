using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Qpi.Events;
using Qpi.Events.Contracts;
using Qpi.MigrationsRunner;

namespace Qpi.Tests.Common;

/// <summary>
/// The real API on a fresh database, with a fake clock and the <see cref="TestJwt"/> signing key.
/// Create one per test class (or per test when a test changes the clock or configuration).
/// </summary>
public class QpiApiFactory(PostgresFixture postgres, IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    /// <summary>Starts at a fixed time; advance it with <c>Clock.Advance(...)</c>.</summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));

    public string ConnectionString { get; } = postgres.NewDatabaseConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Qpi", ConnectionString);
        builder.UseSetting("Jwt:Issuer", TestJwt.Issuer);
        builder.UseSetting("Jwt:Audience", TestJwt.Audience);
        builder.UseSetting("Jwt:SigningKeyPem", TestJwt.PrivateKeyPem);
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    /// <summary>Migrates and seeds this factory's database with <see cref="DatabaseSetup"/>, as a deployment would, then starts the API.</summary>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        DatabaseSetup.RunAsync(ConnectionString).GetAwaiter().GetResult();
        return base.CreateHost(builder);
    }

    /// <summary>A client with no token.</summary>
    public HttpClient CreateAnonymousClient() => CreateClient();

    /// <summary>A client whose requests carry an access token for the user, minted with the test key.</summary>
    public HttpClient CreateClientFor(Guid userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.For(userId, Clock.GetUtcNow()));
        return client;
    }

    /// <summary>Publishes an in-memory event as if a module had, and waits until every handler has run.</summary>
    public async Task PublishAndWaitAsync(IEvent @event)
    {
        await Services.GetRequiredService<IEventPublisher>().PublishAsync(@event);
        await WhenEventsHandledAsync();
    }

    /// <summary>Waits until every queued event (including ones handlers publish) has been handled.</summary>
    public Task WhenEventsHandledAsync() =>
        Services.GetRequiredService<InMemoryEventChannel>().WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(30));

    /// <summary>Runs code against a scoped service, for example a DbContext to arrange or assert data.</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public async Task WithScopeAsync(Func<IServiceProvider, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider);
    }
}
