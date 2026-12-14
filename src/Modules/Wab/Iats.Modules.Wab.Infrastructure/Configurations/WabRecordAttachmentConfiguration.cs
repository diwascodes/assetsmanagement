using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabRecordAttachmentConfiguration : IEntityTypeConfiguration<WabRecordAttachment>
{
    public void Configure(EntityTypeBuilder<WabRecordAttachment> builder)
    {
        builder.ToTable("wab_record_attachment", WabDbContext.SchemaName);
        builder.HasKey(a => a.Id).HasName("pk_wab_record_attachment");

        builder.Property(a => a.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(a => a.TableId)
            .HasColumnName("table_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(a => a.TableName)
            .HasColumnName("table_name")
            .HasColumnType("character varying(130)")
            .HasMaxLength(130);

        builder.Property(a => a.RecordKey)
            .HasColumnName("record_key")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(a => a.ChildSectionId)
            .HasColumnName("child_section_id")
            .HasColumnType("uuid");

        builder.Property(a => a.DocumentType)
            .HasColumnName("document_type")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150);

        builder.Property(a => a.OriginalFileName)
            .HasColumnName("original_file_name")
            .HasColumnType("character varying(255)")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(a => a.StoredFileName)
            .HasColumnName("stored_file_name")
            .HasColumnType("character varying(255)")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(a => a.RelativePath)
            .HasColumnName("relative_path")
            .HasColumnType("character varying(500)")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(a => a.ContentType)
            .HasColumnName("content_type")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150)
            .HasDefaultValue("application/octet-stream")
            .IsRequired();

        builder.Property(a => a.SizeBytes)
            .HasColumnName("size_bytes")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(a => a.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(a => a.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(a => a.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.HasIndex(a => new { a.TableId, a.RecordKey }, "ix_wab_record_attachment_table_key");
        builder.HasIndex(a => a.ChildSectionId, "ix_wab_record_attachment_child_section");
    }
}
