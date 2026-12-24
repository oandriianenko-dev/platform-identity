namespace Qpi.Tenants.DataAccess.Entities;

/// <summary>A tenant (F-004, <c>tenants.tenants</c>). The name and slug rules are applied by the Tenants services.</summary>
public sealed class Tenant
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Unique across all tenants, always generated from the current <see cref="Name"/>.</summary>
    public string Slug { get; private set; } = null!;

    /// <summary>The signed-up user for a sign-up tenant, the platform admin for a platform-created one. Makes <c>UserRegistered</c> handling idempotent.</summary>
    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public List<Membership> Memberships { get; private set; } = [];

    private Tenant()
    {
    }

    public static Tenant Create(string name, string slug, Guid createdBy, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), Name = name, Slug = slug, CreatedBy = createdBy, CreatedAt = now };

    public void Rename(string name, string slug)
    {
        Name = name;
        Slug = slug;
    }
}
