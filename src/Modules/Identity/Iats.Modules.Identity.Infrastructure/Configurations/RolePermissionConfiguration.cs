using Iats.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Identity.Infrastructure.Configurations;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions");
        builder.HasKey(rp => rp.Id);

        builder.Property(rp => rp.RoleName).HasMaxLength(100).IsRequired();
        builder.Property(rp => rp.Permission).HasMaxLength(150).IsRequired();

        builder.HasIndex(rp => new { rp.RoleName, rp.Permission }).IsUnique();
    }
}
