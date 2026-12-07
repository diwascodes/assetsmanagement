using Iats.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Identity.Infrastructure.Configurations;

public sealed class AppSubModuleConfiguration : IEntityTypeConfiguration<AppSubModule>
{
    public void Configure(EntityTypeBuilder<AppSubModule> builder)
    {
        builder.ToTable("sub_modules", "identity");
        builder.HasKey(s => s.Id).HasName("pk_sub_modules");

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(s => s.ModuleId)
            .HasColumnName("module_id")
            .IsRequired();

        builder.Property(s => s.Code)
            .HasColumnName("code")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(s => s.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.Description)
            .HasColumnName("description")
            .HasMaxLength(300);

        builder.Property(s => s.SortOrder)
            .HasColumnName("sort_order")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(s => s.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.HasIndex(s => s.ModuleId, "ix_sub_modules_module_id");
        builder.HasIndex(s => new { s.ModuleId, s.Code }, "ix_sub_modules_module_id_code").IsUnique();
    }
}
