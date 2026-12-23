using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qpi.Identity.Contracts;
using Qpi.Identity.DataAccess;

namespace Qpi.Identity.Services;

internal sealed class AuthService(
    UserManager<User> users,
    IdentityModuleDbContext db,
    AccessTokenIssuer accessTokens,
    TimeProvider clock) : IAuthService
{
    private const int MaxSaveAttempts = 3;

    // Verified against when the email is unknown, so both 401 cases cost the same time (F-002 AC 2).
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<User>(Options.Create(new PasswordHasherOptions { IterationCount = PasswordPolicy.HashIterations }))
            .HashPassword(new User(), Guid.NewGuid().ToString()));

    public async Task<LoginResult> LoginAsync(LoginParameters parameters, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(parameters.Email);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new User(), DummyHash.Value, parameters.Password);
            throw new InvalidCredentialsException();
        }

        var now = clock.GetUtcNow();
        if (LockoutRules.IsLockedOut(user, now))
            throw new UserLockedOutException(user.LockoutEnd!.Value);  // even with the right password (AC 8)

        // UserManager → NfkcPasswordHasher: the same NFKC normalisation as at sign-up (F-001).
        if (!await users.CheckPasswordAsync(user, parameters.Password))
        {
            await SaveUserAsync(user, u => LockoutRules.RecordFailure(u, now), ct);
            throw new InvalidCredentialsException();
        }

        // A new family per login (F-003); stored in the same save as the reset counter.
        var (refreshToken, hash) = RefreshTokenValues.Generate();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TokenHash = hash,
            FamilyId = Guid.CreateVersion7(),
            CreatedAt = now,
            ExpiresAt = now + TokenLifetimes.RefreshToken,
        });
        await SaveUserAsync(user, LockoutRules.RecordSuccess, ct);

        return new LoginResult(accessTokens.Issue(user.Id), refreshToken, accessTokens.ExpiresInSeconds);
    }

    public async Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct)
    {
        if (RefreshTokenValues.TryHash(refreshToken) is not { } hash)
            return;

        // Only the caller's own token (sub); already revoked ones keep their first revocation time.
        var now = clock.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    /// <summary>
    /// Applies the lockout change and saves. A new concurrency stamp makes parallel logins for the same user conflict
    /// instead of overwriting each other's count; the loser reloads and applies its change again.
    /// </summary>
    private async Task SaveUserAsync(User user, Action<User> change, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            change(user);
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException ex) when (attempt < MaxSaveAttempts)
            {
                foreach (var entry in ex.Entries)
                    await entry.ReloadAsync(ct);
            }
        }
    }
}
