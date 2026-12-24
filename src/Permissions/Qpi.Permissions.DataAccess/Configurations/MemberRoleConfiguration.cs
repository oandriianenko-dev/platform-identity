using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qpi.Permissions.DataAccess.Entities;

namespace Qpi.Permissions.DataAccess.Configurations;

internal sealed class MemberRoleConfiguration : IEntityTypeConfiguration<MemberRole>
{
    public void Configure(EntityTypeBuilder<MemberRole> builder)
    {
        builder.ToTable("member_roles");
        builder.HasKey(m => new { m.TenantId, m.UserId });  // one role per member
        builder.HasOne(m => m.Role).WithMany()
            .HasForeignKey(m => m.RoleId)
            .OnDelete(DeleteBehavior.Restrict);             // a role in use can't be deleted
    }
}
