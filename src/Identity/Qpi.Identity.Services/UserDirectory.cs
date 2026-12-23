using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Qpi.Identity.Contracts;
using Qpi.Identity.DataAccess;

namespace Qpi.Identity.Services;

internal sealed class UserDirectory(IdentityModuleDbContext db, ILookupNormalizer normalizer) : IUserDirectory
{
    public Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct)
    {
        var normalized = normalizer.NormalizeEmail(email);
        return db.Users.AsNoTracking()
            .Where(u => u.NormalizedEmail == normalized)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0)
            return new Dictionary<Guid, string>();

        return await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email!, ct);
    }
}
