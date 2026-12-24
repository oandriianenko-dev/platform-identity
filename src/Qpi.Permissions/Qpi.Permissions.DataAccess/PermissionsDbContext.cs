using Microsoft.EntityFrameworkCore;
using Qpi.Permissions.DataAccess.Entities;

namespace Qpi.Permissions.DataAccess;

/// <summary>The Permissions module's tables, in the <c>permissions</c> schema of <c>qpi</c>.</summary>
public sealed class PermissionsDbContext(DbContextOptions<PermissionsDbContext> options) : DbContext(options)
{
    public const string Schema = "permissions";

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<MemberRole> MemberRoles => Set<MemberRole>();

    public static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(PermissionsDbContext).Assembly);
    }
}
