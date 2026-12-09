using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabSchemaConfiguration : IEntityTypeConfiguration<WabSchema>
{
    public void Configure(EntityTypeBuilder<WabSchema> builder)
    {
        builder.ToTable("wab_schema_master", WabDbContext.SchemaName);
        builder.HasKey(s => s.Id).HasName("pk_wab_schema_master");

        builder.Property(s => s.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(s => s.ConnectionId)
            .HasColumnName("connection_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(s => s.SchemaName)
            .HasColumnName("schema_name")
            .HasColumnType("character varying(63)")
            .HasMaxLength(63)
            .IsRequired();

        builder.Property(s => s.DisplayName)
            .HasColumnName("display_name")
            .HasColumnType("character varying(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(s => s.ApplicationModule)
            .HasColumnName("application_module")
            .HasColumnType("character varying(120)")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(s => s.Description)
            .HasColumnName("description")
            .HasColumnType("character varying(1000)")
            .HasMaxLength(1000);

        builder.Property(s => s.Status)
            .HasColumnName("status")
            .HasColumnType("character varying(30)")
            .HasMaxLength(30)
            .HasDefaultValue("Active")
            .IsRequired();

        builder.Property(s => s.IsSystem)
            .HasColumnName("is_system")
            .HasColumnType("boolean")
            .HasDefaultValue(false)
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

        builder.HasOne(s => s.Connection)
            .WithMany(c => c.Schemas)
            .HasForeignKey(s => s.ConnectionId)
            .HasConstraintName("fk_wab_schema_master_connection_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.ConnectionId, s.SchemaName }, "uq_wab_schema_master_conn_schema").IsUnique();
        builder.HasIndex(s => s.Status, "ix_wab_schema_master_status");
    }
}
