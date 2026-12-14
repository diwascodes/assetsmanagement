using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabChildSectionConfiguration : IEntityTypeConfiguration<WabChildSection>
{
    public void Configure(EntityTypeBuilder<WabChildSection> builder)
    {
        builder.ToTable("wab_table_child_section", WabDbContext.SchemaName, t =>
        {
            t.HasCheckConstraint(
                "chk_wab_child_section_not_self",
                "parent_table_id <> child_table_id");
            t.HasCheckConstraint(
                "chk_wab_child_section_max_file_size",
                "max_file_size_mb >= 1 AND max_file_size_mb <= 100");
            t.HasCheckConstraint(
                "chk_wab_child_section_sort_order",
                "sort_order > 0");
        });

        builder.HasKey(s => s.Id).HasName("pk_wab_table_child_section");

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(s => s.ParentTableId)
            .HasColumnName("parent_table_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(s => s.ChildTableId)
            .HasColumnName("child_table_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(s => s.ChildFkColumnName)
            .HasColumnName("child_fk_column_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63)
            .IsRequired();

        builder.Property(s => s.SectionTitle)
            .HasColumnName("section_title")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(s => s.FilterColumnName)
            .HasColumnName("filter_column_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63);

        builder.Property(s => s.FilterValue)
            .HasColumnName("filter_value")
            .HasColumnType("character varying(200)")
            .HasMaxLength(200);

        builder.Property(s => s.SupportsUpload)
            .HasColumnName("supports_upload")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(s => s.AllowMultipleFiles)
            .HasColumnName("allow_multiple_files")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(s => s.AllowedExtensions)
            .HasColumnName("allowed_extensions")
            .HasColumnType("character varying(500)")
            .HasMaxLength(500);

        builder.Property(s => s.MaxFileSizeMb)
            .HasColumnName("max_file_size_mb")
            .HasColumnType("integer")
            .HasDefaultValue(10)
            .IsRequired();

        builder.Property(s => s.AllowAdd)
            .HasColumnName("allow_add")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(s => s.AllowEdit)
            .HasColumnName("allow_edit")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(s => s.AllowDelete)
            .HasColumnName("allow_delete")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(s => s.SortOrder)
            .HasColumnName("sort_order")
            .HasColumnType("integer")
            .HasDefaultValue(1)
            .IsRequired();

        builder.Property(s => s.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(s => s.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(s => s.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(s => s.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.Property(s => s.UpdatedBy)
            .HasColumnName("updated_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.HasOne(s => s.ParentTable)
            .WithMany(t => t.ChildSections)
            .HasForeignKey(s => s.ParentTableId)
            .HasConstraintName("fk_wab_child_section_parent_table_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.ChildTable)
            .WithMany()
            .HasForeignKey(s => s.ChildTableId)
            .HasConstraintName("fk_wab_child_section_child_table_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.ParentTableId, s.SectionTitle }, "uq_wab_child_section_parent_title").IsUnique();
        builder.HasIndex(s => new { s.ParentTableId, s.ChildTableId, s.ChildFkColumnName }, "ix_wab_child_section_parent_child_fk");
        builder.HasIndex(s => new { s.ParentTableId, s.SortOrder }, "ix_wab_child_section_parent_sort");
    }
}
