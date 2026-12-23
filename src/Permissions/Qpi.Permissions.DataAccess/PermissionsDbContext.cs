using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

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

/// <summary>Lets <c>dotnet ef</c> create the context without starting the host.</summary>
internal sealed class PermissionsDbContextFactory : IDesignTimeDbContextFactory<PermissionsDbContext>
{
    public PermissionsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<PermissionsDbContext>();
        PermissionsDbContext.Configure(builder, "Host=localhost;Database=qpi;Username=postgres;Password=postgres");
        return new PermissionsDbContext(builder.Options);
    }
}
