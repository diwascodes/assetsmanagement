using FluentAssertions;
using Iats.Modules.Wab.Api.Controllers;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.Modules.Wab.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Moq;

namespace Iats.Modules.Wab.UnitTests;

public class WabMetadataModelTests
{
    [Fact]
    public void WabDbContext_ConfiguresDedicatedWabMetaSchemaAndFoundationTables()
    {
        var options = new DbContextOptionsBuilder<WabDbContext>()
            .UseNpgsql("Host=localhost;Database=iats;Username=postgres;Password=postgres")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var dbContext = new WabDbContext(options);
        var model = dbContext.Model;

        model.GetDefaultSchema().Should().Be("wab_meta");

        var entityTypes = model.GetEntityTypes().ToList();
        entityTypes.Select(et => et.GetSchema()).Should().OnlyContain(s => s == "wab_meta");

        entityTypes.Select(et => et.GetTableName()).Should().BeEquivalentTo(
        [
            "wab_database_connection",
            "wab_table_master",
            "wab_column_master",
            "wab_data_type_master",
            "wab_table_child_section",
            "wab_record_attachment"
        ]);

        var tableEntity = model.FindEntityType(typeof(WabTable))!;
        tableEntity.FindProperty(nameof(WabTable.ConnectionId))!.GetColumnName().Should().Be("connection_id");

        var colEntity = model.FindEntityType(typeof(WabColumn))!;
        colEntity.FindProperty(nameof(WabColumn.IsFilterable))!.GetColumnName().Should().Be("is_filterable");
        colEntity.FindProperty(nameof(WabColumn.IsSortable))!.GetColumnName().Should().Be("is_sortable");
        colEntity.FindProperty(nameof(WabColumn.IsEncrypted))!.GetColumnName().Should().Be("is_encrypted");
        colEntity.FindProperty(nameof(WabColumn.IsRequired))!.GetColumnName().Should().Be("is_required");
        colEntity.FindProperty(nameof(WabColumn.ParentColumnName))!.GetColumnName().Should().Be("parent_column_name");
        colEntity.FindProperty(nameof(WabColumn.CascadeFilterColumn))!.GetColumnName().Should().Be("cascade_filter_column");
        colEntity.FindProperty(nameof(WabColumn.IsJsonAttachment))!.GetColumnName().Should().Be("is_json_attachment");
        var jsonAttachmentTypesProp = colEntity.FindProperty(nameof(WabColumn.JsonAttachmentTypes))!;
        jsonAttachmentTypesProp.GetColumnName().Should().Be("json_attachment_types");
        jsonAttachmentTypesProp.GetColumnType().Should().Be("text");
        jsonAttachmentTypesProp.GetMaxLength().Should().BeNull();

        var sectionEntity = model.FindEntityType(typeof(WabChildSection))!;
        sectionEntity.FindProperty(nameof(WabChildSection.SupportsUpload))!.GetColumnName().Should().Be("supports_upload");
        sectionEntity.FindProperty(nameof(WabChildSection.AllowMultipleFiles))!.GetColumnName().Should().Be("allow_multiple_files");
    }

    [Fact]
    public void WabDbContext_SeedsTwentyTwoDataTypes()
    {
        var options = new DbContextOptionsBuilder<WabDbContext>()
            .UseNpgsql("Host=localhost;Database=iats;Username=postgres;Password=postgres")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var dbContext = new WabDbContext(options);
        var designTimeModel = dbContext.GetService<IDesignTimeModel>().Model;

        var dtEntity = designTimeModel.FindEntityType(typeof(WabDataType))!;
        dtEntity.GetSeedData().Should().HaveCount(22);
    }

    [Fact]
    public async Task WabMetadataCatalogService_MapsDataTypesToDtos()
    {
        var repo = new Mock<IWabMetadataCatalogRepository>();
        repo.Setup(r => r.GetDataTypesAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(WabSeedCatalog.GetDataTypes());

        var sut = new WabMetadataCatalogService(repo.Object);

        var dataTypes = await sut.GetDataTypesAsync();

        dataTypes.Should().HaveCount(22);
        dataTypes.Should().ContainSingle(dt => dt.TypeName == "NUMERIC" && dt.SupportsPrecision && dt.SupportsScale && !dt.SupportsIdentity);
        dataTypes.Should().ContainSingle(dt => dt.TypeName == "BIGINT" && dt.SupportsIdentity && dt.AllowedIdentityModes == "ALWAYS,BY DEFAULT");
    }
}
