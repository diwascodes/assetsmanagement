using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Wab.Infrastructure.Configurations;

public sealed class WabDatabaseConnectionConfiguration : IEntityTypeConfiguration<WabDatabaseConnection>
{
    public void Configure(EntityTypeBuilder<WabDatabaseConnection> builder)
    {
        builder.ToTable("wab_database_connection", WabDbContext.SchemaName, t =>
        {
            t.HasCheckConstraint("chk_wab_database_connection_port_range", "port >= 1 AND port <= 65535");
        });
        builder.HasKey(c => c.Id).HasName("pk_wab_database_connection");

        builder.Property(c => c.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .HasDefaultValueSql("gen_random_uuid()");

        builder.Property(c => c.EnvironmentId)
            .HasColumnName("environment_id")
            .HasColumnType("uuid")
            .IsRequired();

        builder.Property(c => c.ConnectionName)
            .HasColumnName("connection_name")
            .HasColumnType("character varying(100)")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(c => c.Host)
            .HasColumnName("host")
            .HasColumnType("character varying(255)")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(c => c.Port)
            .HasColumnName("port")
            .HasColumnType("integer")
            .HasDefaultValue(5432)
            .IsRequired();

        builder.Property(c => c.DatabaseName)
            .HasColumnName("database_name")
            .HasColumnType("character varying(128)")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(c => c.Username)
            .HasColumnName("username")
            .HasColumnType("character varying(128)")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(c => c.PasswordSecretRef)
            .HasColumnName("password_secret_ref")
            .HasColumnType("character varying(255)")
            .HasMaxLength(255);

        builder.Property(c => c.SslMode)
            .HasColumnName("ssl_mode")
            .HasColumnType("character varying(30)")
            .HasMaxLength(30)
            .HasDefaultValue("Verify-Full")
            .IsRequired();

        builder.Property(c => c.PgVersion)
            .HasColumnName("pg_version")
            .HasColumnType("character varying(50)")
            .HasMaxLength(50);

        builder.Property(c => c.LastLatencyMs)
            .HasColumnName("last_latency_ms")
            .HasColumnType("integer");

        builder.Property(c => c.LastTestedAt)
            .HasColumnName("last_tested_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(c => c.LastTestSucceeded)
            .HasColumnName("last_test_succeeded")
            .HasColumnType("boolean");

        builder.Property(c => c.LastTestMessage)
            .HasColumnName("last_test_message")
            .HasColumnType("character varying(500)")
            .HasMaxLength(500);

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

        builder.HasOne(c => c.Environment)
            .WithMany(e => e.Connections)
            .HasForeignKey(c => c.EnvironmentId)
            .HasConstraintName("fk_wab_database_connection_environment_id")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.ConnectionName, "uq_wab_database_connection_name").IsUnique();
        builder.HasIndex(c => c.EnvironmentId, "ix_wab_database_connection_environment_id");
        builder.HasIndex(c => c.IsActive, "ix_wab_database_connection_is_active");
    }
}
