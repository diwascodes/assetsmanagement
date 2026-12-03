using Iats.Modules.Assets.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Iats.Modules.Assets.Infrastructure.Configurations;

public sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets", "asset");
        builder.HasKey(i => i.Id).HasName("pk_assets");

        builder.Property(i => i.Id)
            .HasColumnName("id");

        builder.Property(i => i.AssetName)
            .HasColumnName("asset_name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(i => i.AssetClass)
            .HasColumnName("asset_class")
            .HasMaxLength(20);

        builder.Ignore(i => i.IsActive);

        builder.Property(i => i.CreatedAt)
            .HasColumnName("created_date")
            .IsRequired();

        builder.Property(i => i.UpdatedAt)
            .HasColumnName("modified_date");
    }
}
