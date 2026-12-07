using Iats.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Identity.Infrastructure.Configurations;

public sealed class AppModuleConfiguration : IEntityTypeConfiguration<AppModule>
{
    public void Configure(EntityTypeBuilder<AppModule> builder)
    {
        builder.ToTable("modules", "identity");
        builder.HasKey(m => m.Id).HasName("pk_modules");

        builder.Property(m => m.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(m => m.Code)
            .HasColumnName("code")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(m => m.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(m => m.Description)
            .HasColumnName("description")
            .HasMaxLength(300);

        builder.Property(m => m.SortOrder)
            .HasColumnName("sort_order")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(m => m.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.HasIndex(m => m.Code, "ix_modules_code").IsUnique();

        builder.HasMany(m => m.SubModules)
            .WithOne(s => s.Module)
            .HasForeignKey(s => s.ModuleId)
            .HasConstraintName("fk_sub_modules_modules_module_id")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
