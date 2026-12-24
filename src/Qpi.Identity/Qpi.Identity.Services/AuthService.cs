using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Exceptions;
using Qpi.Identity.Contracts.Models;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services.Rules;
using Qpi.Identity.Services.Tokens;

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
        var (refreshToken, entity) = RefreshTokenRules.Issue(user.Id, Guid.CreateVersion7(), now);
        db.RefreshTokens.Add(entity);
        await SaveUserAsync(user, LockoutRules.RecordSuccess, ct);

        return new LoginResult(accessTokens.Issue(user.Id), refreshToken, accessTokens.ExpiresInSeconds);
    }

    public async Task<LoginResult> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        if (RefreshTokenValues.TryHash(refreshToken) is not { } hash)
            throw new InvalidRefreshTokenException();

        // F-003 refresh flow: one local transaction. The row lock makes a parallel refresh with the same token wait,
        // then see it consumed (reuse), so at most one of them succeeds (AC 5).
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var token = (await db.RefreshTokens
            .FromSql($"SELECT * FROM identity.refresh_tokens WHERE token_hash = {hash} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault()
            ?? throw new InvalidRefreshTokenException();

        var now = clock.GetUtcNow();
        switch (RefreshTokenRules.StateOf(token, now))
        {
            case RefreshTokenState.Consumed:
                // Reuse: revoke the whole family, the legitimate client's newest token included (AC 2).
                await db.RefreshTokens
                    .Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
                await transaction.CommitAsync(ct);
                throw new InvalidRefreshTokenException();
            case RefreshTokenState.Revoked or RefreshTokenState.Expired:
                throw new InvalidRefreshTokenException();
        }

        token.ConsumedAt = now;
        var (newToken, entity) = RefreshTokenRules.Issue(token.UserId, token.FamilyId, now);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new LoginResult(accessTokens.Issue(token.UserId), newToken, accessTokens.ExpiresInSeconds);
    }

    public async Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct)
    {
        if (RefreshTokenValues.TryHash(refreshToken) is not { } hash)
            return;

        // Only the caller's own, still valid token (sub). Already revoked ones keep their first revocation time;
        // consumed or expired ones can't be used anyway (F-003).
        var now = clock.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId
                && t.ConsumedAt == null && t.RevokedAt == null && t.ExpiresAt > now)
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
