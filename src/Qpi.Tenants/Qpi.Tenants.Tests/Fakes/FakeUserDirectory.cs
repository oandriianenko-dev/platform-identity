using System.Collections.Concurrent;
using Qpi.Identity.Contracts;

namespace Qpi.Tenants.Tests.Fakes;

/// <summary>Stands in for Identity's user lookups (F-001).</summary>
public sealed class FakeUserDirectory : IUserDirectory
{
    private readonly ConcurrentDictionary<Guid, string> _emails = new();

    public void Add(Guid userId, string email) => _emails[userId] = email;

    public string EmailOf(Guid userId) => _emails[userId];

    public Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct) =>
        Task.FromResult(_emails.Where(e => string.Equals(e.Value, email, StringComparison.OrdinalIgnoreCase))
            .Select(e => (Guid?)e.Key).FirstOrDefault());

    public Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            userIds.Where(_emails.ContainsKey).ToDictionary(id => id, id => _emails[id]));
}
