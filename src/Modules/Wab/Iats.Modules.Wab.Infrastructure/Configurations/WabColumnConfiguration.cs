using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabColumnConfiguration : IEntityTypeConfiguration<WabColumn>
{
    public void Configure(EntityTypeBuilder<WabColumn> builder)
    {
        builder.ToTable("wab_column_master", WabDbContext.SchemaName, t =>
        {
            t.HasCheckConstraint(
                "chk_wab_column_master_identity_mode",
                "identity_mode IN ('NONE', 'ALWAYS', 'BY DEFAULT')");
            t.HasCheckConstraint(
                "chk_wab_column_master_pk_not_null",
                "NOT (is_primary_key = true AND is_nullable = true)");
            t.HasCheckConstraint(
                "chk_wab_column_master_ordinal_pos",
                "ordinal_position > 0");
        });
        builder.HasKey(c => c.Id).HasName("pk_wab_column_master");

        builder.Property(c => c.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(c => c.TableId)
            .HasColumnName("table_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(c => c.DataTypeId)
            .HasColumnName("data_type_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(c => c.OrdinalPosition)
            .HasColumnName("ordinal_position")
            .HasColumnType("integer")
            .IsRequired();

        builder.Property(c => c.ColumnName)
            .HasColumnName("column_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63)
            .IsRequired();

        builder.Property(c => c.DisplayName)
            .HasColumnName("display_name")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(c => c.Description)
            .HasColumnName("description")
            .HasColumnType("character varying(1000)")
            .HasMaxLength(1000);

        builder.Property(c => c.Length)
            .HasColumnName("length")
            .HasColumnType("integer");

        builder.Property(c => c.Precision)
            .HasColumnName("precision")
            .HasColumnType("integer");

        builder.Property(c => c.Scale)
            .HasColumnName("scale")
            .HasColumnType("integer");

        builder.Property(c => c.IsPrimaryKey)
            .HasColumnName("is_primary_key")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.IsForeignKey)
            .HasColumnName("is_foreign_key")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.FkReference)
            .HasColumnName("fk_reference")
            .HasColumnType("character varying(200)")
            .HasMaxLength(200);

        builder.Property(c => c.ParentColumnName)
            .HasColumnName("parent_column_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63);

        builder.Property(c => c.CascadeFilterColumn)
            .HasColumnName("cascade_filter_column")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63);

        builder.Property(c => c.IsNullable)
            .HasColumnName("is_nullable")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(c => c.IsRequired)
            .HasColumnName("is_required")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.IsUnique)
            .HasColumnName("is_unique")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.DefaultValue)
            .HasColumnName("default_value")
            .HasColumnType("character varying(500)")
            .HasMaxLength(500);

        builder.Property(c => c.IdentityMode)
            .HasColumnName("identity_mode")
            .HasColumnType("character varying(20)")
            .HasMaxLength(20)
            .HasDefaultValue(WabIdentityModes.None)
            .IsRequired();

        builder.Property(c => c.InGrid)
            .HasColumnName("in_grid")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(c => c.InForm)
            .HasColumnName("in_form")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(c => c.IsFilterable)
            .HasColumnName("is_filterable")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.IsSortable)
            .HasColumnName("is_sortable")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.IsEncrypted)
            .HasColumnName("is_encrypted")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.IsJsonAttachment)
            .HasColumnName("is_json_attachment")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(c => c.JsonAttachmentTypes)
            .HasColumnName("json_attachment_types")
            .HasColumnType("text");

        builder.Property(c => c.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(c => c.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(c => c.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(c => c.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.Property(c => c.UpdatedBy)
            .HasColumnName("updated_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.HasOne(c => c.Table)
            .WithMany(t => t.Columns)
            .HasForeignKey(c => c.TableId)
            .HasConstraintName("fk_wab_column_master_table_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.DataType)
            .WithMany(dt => dt.Columns)
            .HasForeignKey(c => c.DataTypeId)
            .HasConstraintName("fk_wab_column_master_data_type_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.TableId, c.ColumnName }, "uq_wab_column_master_table_col").IsUnique();
        builder.HasIndex(c => new { c.TableId, c.OrdinalPosition }, "ix_wab_column_master_table_ordinal");
    }
}
