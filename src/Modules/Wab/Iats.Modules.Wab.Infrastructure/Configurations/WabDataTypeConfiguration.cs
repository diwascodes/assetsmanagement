using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabDataTypeConfiguration : IEntityTypeConfiguration<WabDataType>
{
    public void Configure(EntityTypeBuilder<WabDataType> builder)
    {
        builder.ToTable("wab_data_type_master", WabDbContext.SchemaName, t =>
        {
            t.HasCheckConstraint(
                "chk_wab_data_type_master_scale_requires_precision",
                "NOT (supports_scale = true AND supports_precision = false)");
        });
        builder.HasKey(dt => dt.Id).HasName("pk_wab_data_type_master");

        builder.Property(dt => dt.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(dt => dt.TypeName)
            .HasColumnName("type_name")
            .HasColumnType("character varying(50)")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(dt => dt.PgKeyword)
            .HasColumnName("pg_keyword")
            .HasColumnType("character varying(60)")
            .HasMaxLength(60)
            .IsRequired();

        builder.Property(dt => dt.Category)
            .HasColumnName("category")
            .HasColumnType("character varying(40)")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(dt => dt.SupportsLength)
            .HasColumnName("supports_length")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(dt => dt.DefaultLength)
            .HasColumnName("default_length")
            .HasColumnType("integer");

        builder.Property(dt => dt.MaxLength)
            .HasColumnName("max_length")
            .HasColumnType("integer");

        builder.Property(dt => dt.SupportsPrecision)
            .HasColumnName("supports_precision")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(dt => dt.DefaultPrecision)
            .HasColumnName("default_precision")
            .HasColumnType("integer");

        builder.Property(dt => dt.MaxPrecision)
            .HasColumnName("max_precision")
            .HasColumnType("integer");

        builder.Property(dt => dt.SupportsScale)
            .HasColumnName("supports_scale")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(dt => dt.DefaultScale)
            .HasColumnName("default_scale")
            .HasColumnType("integer");

        builder.Property(dt => dt.MinScale)
            .HasColumnName("min_scale")
            .HasColumnType("integer");

        builder.Property(dt => dt.MaxScale)
            .HasColumnName("max_scale")
            .HasColumnType("integer");

        builder.Property(dt => dt.SupportsIdentity)
            .HasColumnName("supports_identity")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(dt => dt.AllowedIdentityModes)
            .HasColumnName("allowed_identity_modes")
            .HasColumnType("character varying(50)")
            .HasMaxLength(50);

        builder.Property(dt => dt.UiInputHint)
            .HasColumnName("ui_input_hint")
            .HasColumnType("character varying(40)")
            .HasMaxLength(40)
            .HasDefaultValue("text")
            .IsRequired();

        builder.Property(dt => dt.SortOrder)
            .HasColumnName("sort_order")
            .HasColumnType("integer")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(dt => dt.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(dt => dt.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(dt => dt.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.HasIndex(dt => dt.TypeName, "uq_wab_data_type_master_type_name").IsUnique();
        builder.HasIndex(dt => dt.Category, "ix_wab_data_type_master_category");
        builder.HasIndex(dt => dt.SortOrder, "ix_wab_data_type_master_sort_order");

        builder.HasData(WabSeedCatalog.GetDataTypes());
    }
}
