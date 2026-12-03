using Iats.Modules.Configuration.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace Iats.Modules.Configuration.Infrastructure;

public sealed class LookupValueConfiguration : IEntityTypeConfiguration<LookupValue>
{
    public void Configure(EntityTypeBuilder<LookupValue> builder)
    {
        //builder.ToTable("lookup_values", "lookup");
        //builder.HasKey(x => x.Id);

        //builder.Property(x => x.Id)
        //    .HasColumnName("lookup_id")
        //    .UseIdentityByDefaultColumn()
        //    .HasIdentityOptions(startValue: 1000);

        //builder.Property(x => x.LookupType).HasColumnName("lookup_type").HasMaxLength(50).IsRequired();
        //builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(50).IsRequired();
        //builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        //builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0).IsRequired();
        //builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();

        //builder.HasIndex(x => new { x.LookupType, x.Code }).IsUnique();
    }
}