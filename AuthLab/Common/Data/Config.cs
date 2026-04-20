using AuthLab.Common.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthLab.Common.Data;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.Email).IsRequired().HasMaxLength(256);
        builder.Property(u => u.PasswordHash).HasMaxLength(1256);

        // rel
        builder
            .HasMany(u => u.Roles)
            .WithMany(r => r.Users)
            .UsingEntity(e => e.ToTable("UserRoles"));

        builder
            .HasMany(u => u.RefreshTokens)
            .WithOne(r => r.User)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(u => u.OauthAccounts)
            .WithOne(r => r.User)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Name).IsRequired().HasMaxLength(25);

        builder.HasData(SeedData.Roles);
    }
}

public sealed class OtpCodeConfig : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("OtpCodes");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.UserId).IsRequired();
        builder.Property(v => v.HashedValue).IsRequired().HasMaxLength(600);
    }
}

public sealed class RefreshTokenConfig : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshToken");

        builder.HasKey(r => r.Id);

        builder.HasIndex(r => r.Value).IsUnique();
        builder.Property(r => r.Value).IsRequired().HasMaxLength(65);
    }
}

public sealed class OauthAccountConfiguration : IEntityTypeConfiguration<OauthAccount>
{
    public void Configure(EntityTypeBuilder<OauthAccount> builder)
    {
        builder.ToTable("OauthAccounts");
        builder.HasKey(o => o.Id);
        builder.HasIndex(o => new { o.Provider, o.ProviderUserSubject }).IsUnique();
        builder.Property(o => o.ProviderUserSubject).HasMaxLength(255);

        builder.Property(o => o.Provider).HasConversion<string>();
    }
}
