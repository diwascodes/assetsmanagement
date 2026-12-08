using Iats.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Identity.Infrastructure.Configurations;

public sealed class RoleModulePermissionConfiguration : IEntityTypeConfiguration<RoleModulePermission>
{
    public void Configure(EntityTypeBuilder<RoleModulePermission> builder)
    {
        builder.ToTable("role_module_permissions", "identity");
        builder.HasKey(p => p.Id).HasName("pk_role_module_permissions");

        builder.Property(p => p.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(p => p.RoleId)
            .HasColumnName("role_id")
            .IsRequired();

        builder.Property(p => p.ModuleId)
            .HasColumnName("module_id")
            .IsRequired();

        builder.Property(p => p.SubModuleId)
            .HasColumnName("sub_module_id");

        builder.Property(p => p.CanView)
            .HasColumnName("can_view")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(p => p.CanAdd)
            .HasColumnName("can_add")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(p => p.CanEdit)
            .HasColumnName("can_edit")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(p => p.CanDelete)
            .HasColumnName("can_delete")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasOne<ApplicationRole>()
            .WithMany()
            .HasForeignKey(p => p.RoleId)
            .HasConstraintName("fk_role_module_permissions_roles_role_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Module)
            .WithMany()
            .HasForeignKey(p => p.ModuleId)
            .HasConstraintName("fk_role_module_permissions_modules_module_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.SubModule)
            .WithMany()
            .HasForeignKey(p => p.SubModuleId)
            .HasConstraintName("fk_role_module_permissions_sub_modules_sub_module_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => new { p.RoleId, p.ModuleId }, "ix_role_module_permissions_role_module")
            .IsUnique()
            .HasFilter("sub_module_id IS NULL");

        builder.HasIndex(p => new { p.RoleId, p.ModuleId, p.SubModuleId }, "ix_role_module_permissions_role_submodule")
            .IsUnique()
            .HasFilter("sub_module_id IS NOT NULL");
    }
}
