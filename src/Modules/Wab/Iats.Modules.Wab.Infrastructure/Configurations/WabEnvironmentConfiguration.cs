using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabEnvironmentConfiguration : IEntityTypeConfiguration<WabEnvironment>
{
    public void Configure(EntityTypeBuilder<WabEnvironment> builder)
    {
        builder.ToTable("wab_environment_master", WabDbContext.SchemaName);
        builder.HasKey(e => e.Id).HasName("pk_wab_environment_master");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.Code)
            .HasColumnName("code")
            .HasColumnType("character varying(20)")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(e => e.Name)
            .HasColumnName("name")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasColumnName("description")
            .HasColumnType("character varying(500)")
            .HasMaxLength(500);

        builder.Property(e => e.SortOrder)
            .HasColumnName("sort_order")
            .HasColumnType("integer")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(e => e.IsProduction)
            .HasColumnName("is_production")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(e => e.RequiresApproval)
            .HasColumnName("requires_approval")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(e => e.BadgeCssClass)
            .HasColumnName("badge_css_class")
            .HasColumnType("character varying(50)")
            .HasMaxLength(50);

        builder.Property(e => e.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.HasIndex(e => e.Code, "uq_wab_environment_master_code").IsUnique();
        builder.HasIndex(e => e.SortOrder, "ix_wab_environment_master_sort_order");

        builder.HasData(WabSeedCatalog.GetEnvironments());
    }
}
