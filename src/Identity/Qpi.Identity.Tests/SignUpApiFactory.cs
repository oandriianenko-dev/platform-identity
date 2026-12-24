using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Events.Contracts;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Events.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests;

/// <summary>
/// The real API with a fake <see cref="ITenantNameService"/> (F-004 implements the real one),
/// a recorder for <see cref="UserRegistered"/>, and a switch that makes saving users fail.
/// </summary>
internal sealed class SignUpApiFactory(PostgresFixture postgres, int signUpPermitLimit = 1000)
    : QpiApiFactory(postgres, new Dictionary<string, string?>
    {
        ["RateLimiting:SignUp:PermitLimit"] = signUpPermitLimit.ToString(CultureInfo.InvariantCulture),
    })
{
    public FakeTenantNameService TenantNames { get; } = new();
    public UserRegisteredRecorder Registered { get; } = new();

    /// <summary>When set, every <c>SaveChanges</c> on the Identity context throws, as a failing database would.</summary>
    public bool FailSaves { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ITenantNameService>(TenantNames);
            services.AddSingleton<IEventHandler<UserRegistered>>(Registered);
            services.ConfigureDbContext<IdentityModuleDbContext>(o => o.AddInterceptors(new FailingSaveInterceptor(this)));
        });
    }

    public Task<HttpResponseMessage> SignUpAsync(string email, string password = "correct horse battery", string? tenantName = "Tenant Brand One") =>
        CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/sign-up", new { email, password, tenantName }, TestContext.Current.CancellationToken);

    public Task<List<User>> UsersAsync() =>
        WithScopeAsync(sp => sp.GetRequiredService<IdentityModuleDbContext>().Users.AsNoTracking().ToListAsync());

    private sealed class FailingSaveInterceptor(SignUpApiFactory factory) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            factory.FailSaves
                ? throw new DbUpdateException("Simulated database failure.")
                : ValueTask.FromResult(result);
    }
}

internal sealed class UserRegisteredRecorder : IEventHandler<UserRegistered>
{
    private readonly ConcurrentQueue<UserRegistered> _events = new();

    public IReadOnlyList<UserRegistered> Events => [.. _events];

    public Task HandleAsync(UserRegistered @event, CancellationToken ct)
    {
        _events.Enqueue(@event);
        return Task.CompletedTask;
    }
}
