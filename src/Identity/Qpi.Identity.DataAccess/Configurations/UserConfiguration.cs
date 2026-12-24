using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Qpi.Identity.DataAccess.Entities;

namespace Qpi.Identity.DataAccess.Configurations;

/// <summary><c>identity.users</c> (F-001). UserName is the email, so both get the same limits.</summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(u => u.Email).IsRequired().HasMaxLength(User.EmailMaxLength);
        builder.Property(u => u.NormalizedEmail).IsRequired().HasMaxLength(User.EmailMaxLength);
        builder.Property(u => u.UserName).IsRequired().HasMaxLength(User.EmailMaxLength);
        builder.Property(u => u.NormalizedUserName).IsRequired().HasMaxLength(User.EmailMaxLength);
        builder.Property(u => u.PasswordHash).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();

        // One account per email, regardless of letter case: enforced by the database (F-001).
        builder.HasIndex(u => u.NormalizedEmail).IsUnique().HasDatabaseName("ix_users_normalized_email");
        builder.HasIndex(u => u.NormalizedUserName).IsUnique().HasDatabaseName("ix_users_normalized_user_name");

        // Not used by any feature (no phone numbers, no 2FA).
        builder.Ignore(u => u.PhoneNumber);
        builder.Ignore(u => u.PhoneNumberConfirmed);
        builder.Ignore(u => u.TwoFactorEnabled);
    }
}
