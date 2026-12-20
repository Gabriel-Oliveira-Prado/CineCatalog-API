using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Name).IsRequired().HasMaxLength(60);
        builder.Property(user => user.NameKey).IsRequired().HasMaxLength(120);
        builder.HasIndex(user => user.NameKey).IsUnique();
        builder.Property(user => user.Email)
            .HasConversion(email => email.Value, value => EmailAddress.Create(value))
            .IsRequired()
            .HasMaxLength(250);
        builder.HasIndex(user => user.Email).IsUnique();

        builder.Property(user => user.PasswordHash).IsRequired();
        builder.Property(user => user.SessionTokenHash)
            .HasColumnName("RefreshToken")
            .HasMaxLength(64);
        builder.HasIndex(user => user.SessionTokenHash)
            .IsUnique()
            .HasDatabaseName("IX_Users_RefreshToken")
            .HasFilter("[RefreshToken] IS NOT NULL");
        builder.Property(user => user.SessionExpiresAt).HasColumnName("RefreshTokenExpiry");
        builder.Property(user => user.CreatedAt).IsRequired();
        builder.Property(user => user.UpdatedAt).IsRequired();
        builder.Property(user => user.IsActive).IsRequired().IsConcurrencyToken();
        builder.Property(user => user.AccessLevel)
            .IsConcurrencyToken()
            .HasDefaultValue(AccountLevel.Standard)
            .HasSentinel(AccountLevel.Standard)
            .IsRequired();
        builder.ToTable("Users", table => table.HasCheckConstraint("CK_Users_AccessLevel", "[AccessLevel] IN (1, 2, 3, 4)"));
        // Keep the existing nvarchar(max) schema; the domain object enforces the URL limit.
        builder.Property(user => user.AvatarUrl);
        builder.Property(user => user.Bio).HasMaxLength(User.MaxBioLength);

        builder.Navigation(user => user.Reviews).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(user => user.Favorites).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
