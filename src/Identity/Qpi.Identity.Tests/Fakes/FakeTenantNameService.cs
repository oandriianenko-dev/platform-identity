using System.Collections.Concurrent;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;

namespace Qpi.Identity.Tests.Fakes;

/// <summary>Stands in for F-004's <see cref="ITenantNameService"/>: names are taken or invalid only when a test says so.</summary>
internal sealed class FakeTenantNameService : ITenantNameService
{
    public ConcurrentDictionary<string, bool> TakenNames { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentDictionary<string, bool> InvalidNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Task<bool> IsNameAvailableAsync(string name, CancellationToken ct)
    {
        if (InvalidNames.ContainsKey(name))
            throw new InvalidTenantNameException("Tenant name may contain only Latin letters, digits, spaces and - _ . & '.");
        return Task.FromResult(!TakenNames.ContainsKey(name));
    }
}
