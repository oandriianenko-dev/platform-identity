using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Qpi.Identity.DataAccess.Entities;

namespace Qpi.Identity.DataAccess;

/// <summary>
/// The Identity module's tables, in the <c>identity</c> schema of <c>qpi</c>.
/// Derives from <see cref="IdentityUserContext{TUser,TKey}"/>: no ASP.NET Core Identity role tables,
/// because roles live in the Permissions module (architecture Q5).
/// </summary>
public sealed class IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options)
    : IdentityUserContext<User, Guid>(options)
{
    public const string Schema = "identity";

    /// <summary><c>identity.refresh_tokens</c> (F-002 issues and revokes, F-003 rotates).</summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        builder.Entity<User>().ToTable("users");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        builder.ApplyConfigurationsFromAssembly(typeof(IdentityModuleDbContext).Assembly);
    }
}
