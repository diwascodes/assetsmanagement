using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabTableConfiguration : IEntityTypeConfiguration<WabTable>
{
    public void Configure(EntityTypeBuilder<WabTable> builder)
    {
        builder.ToTable("wab_table_master", WabDbContext.SchemaName);
        builder.HasKey(t => t.Id).HasName("pk_wab_table_master");

        builder.Ignore(t => t.DomainEvents);
        builder.Ignore(t => t.SchemaName);

        builder.Property(t => t.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(t => t.ConnectionId)
            .HasColumnName("connection_id")
            .HasColumnType("uuid");

        builder.Property(t => t.TableName)
            .HasColumnName("table_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63)
            .IsRequired();

        builder.Property(t => t.DisplayName)
            .HasColumnName("display_name")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(t => t.ApplicationModule)
            .HasColumnName("application_module")
            .HasColumnType("character varying(120)")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(t => t.TableType)
            .HasColumnName("table_type")
            .HasColumnType("character varying(40)")
            .HasMaxLength(40)
            .HasDefaultValue("Transactional")
            .IsRequired();

        builder.Property(t => t.IsLookup)
            .HasColumnName("is_lookup")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(t => t.AssetCategory)
            .HasColumnName("asset_category")
            .HasColumnType("character varying(30)")
            .HasMaxLength(30);

        builder.Property(t => t.Description)
            .HasColumnName("description")
            .HasColumnType("character varying(1000)")
            .HasMaxLength(1000);

        builder.Property(t => t.AuditEnabled)
            .HasColumnName("audit_enabled")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(t => t.Status)
            .HasColumnName("status")
            .HasColumnType("character varying(30)")
            .HasMaxLength(30)
            .HasDefaultValue("Draft")
            .IsRequired();

        builder.Property(t => t.Version)
            .HasColumnName("version")
            .HasColumnType("character varying(20)")
            .HasMaxLength(20)
            .HasDefaultValue("v1.0")
            .IsRequired();

        builder.Property(t => t.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(t => t.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("now()")
            .IsRequired();

        builder.Property(t => t.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(t => t.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.Property(t => t.UpdatedBy)
            .HasColumnName("updated_by")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100);

        builder.HasOne(t => t.Connection)
            .WithMany(c => c.Tables)
            .HasForeignKey(t => t.ConnectionId)
            .HasConstraintName("fk_wab_table_master_connection_id")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(t => t.TableName, "uq_wab_table_master_table_name").IsUnique();
        builder.HasIndex(t => t.Status, "ix_wab_table_master_status");
    }
}
