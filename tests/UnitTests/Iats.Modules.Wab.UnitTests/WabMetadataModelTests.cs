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
    public void WabDbContext_ConfiguresDedicatedWabMetaSchemaAndSixFoundationTables()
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
            "wab_environment_master",
            "wab_database_connection",
            "wab_schema_master",
            "wab_table_master",
            "wab_column_master",
            "wab_data_type_master",
            "wab_table_child_section",
            "wab_record_attachment"
        ]);

        var colEntity = model.FindEntityType(typeof(WabColumn))!;
        colEntity.FindProperty(nameof(WabColumn.IsFilterable))!.GetColumnName().Should().Be("is_filterable");
        colEntity.FindProperty(nameof(WabColumn.IsSortable))!.GetColumnName().Should().Be("is_sortable");
        colEntity.FindProperty(nameof(WabColumn.IsEncrypted))!.GetColumnName().Should().Be("is_encrypted");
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
    public void WabDbContext_SeedsFourEnvironmentsAndTwentyTwoDataTypes()
    {
        var options = new DbContextOptionsBuilder<WabDbContext>()
            .UseNpgsql("Host=localhost;Database=iats;Username=postgres;Password=postgres")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var dbContext = new WabDbContext(options);
        var designTimeModel = dbContext.GetService<IDesignTimeModel>().Model;

        var envEntity = designTimeModel.FindEntityType(typeof(WabEnvironment))!;
        envEntity.GetSeedData().Should().HaveCount(4);

        var dtEntity = designTimeModel.FindEntityType(typeof(WabDataType))!;
        dtEntity.GetSeedData().Should().HaveCount(22);
    }

    [Fact]
    public async Task WabMetadataCatalogService_MapsEnvironmentsAndDataTypesToDtos()
    {
        var repo = new Mock<IWabMetadataCatalogRepository>();
        repo.Setup(r => r.GetEnvironmentsAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(WabSeedCatalog.GetEnvironments());
        repo.Setup(r => r.GetDataTypesAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(WabSeedCatalog.GetDataTypes());

        var sut = new WabMetadataCatalogService(repo.Object);

        var envs = await sut.GetEnvironmentsAsync();
        var dataTypes = await sut.GetDataTypesAsync();

        envs.Should().HaveCount(4);
        envs.Select(e => e.Code).Should().ContainInOrder("DEV", "QA", "UAT", "PROD");

        dataTypes.Should().HaveCount(22);
        dataTypes.Should().ContainSingle(dt => dt.TypeName == "NUMERIC" && dt.SupportsPrecision && dt.SupportsScale && !dt.SupportsIdentity);
        dataTypes.Should().ContainSingle(dt => dt.TypeName == "BIGINT" && dt.SupportsIdentity && dt.AllowedIdentityModes == "ALWAYS,BY DEFAULT");
    }

    [Fact]
    public async Task WabMetadataUiController_Index_PopulatesViewModelWithCategoryFilter()
    {
        var catalog = new Mock<IWabMetadataCatalogService>();
        var schemaService = new Mock<IWabSchemaService>();
        var provisioner = new Mock<IWabSchemaProvisioner>();

        catalog.Setup(c => c.GetFoundationTableSummariesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabFoundationTableDto("wab_meta", "wab_environment_master", "Environments", 4)]);
        catalog.Setup(c => c.GetEnvironmentsAsync(false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabEnvironmentDto(Guid.NewGuid(), "DEV", "Development", "Dev", 1, false, false, "badge-dev", true)]);
        catalog.Setup(c => c.GetDataTypesAsync(false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(WabSeedCatalog.GetDataTypes()
                .Select(dt => new WabDataTypeDto(
                    dt.Id, dt.TypeName, dt.PgKeyword, dt.Category,
                    dt.SupportsLength, dt.DefaultLength, dt.MaxLength,
                    dt.SupportsPrecision, dt.DefaultPrecision, dt.MaxPrecision,
                    dt.SupportsScale, dt.DefaultScale, dt.MinScale, dt.MaxScale,
                    dt.SupportsIdentity, dt.AllowedIdentityModes, dt.UiInputHint, dt.SortOrder, dt.IsActive))
                .ToList());
        schemaService.Setup(s => s.GetConnectionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabConnectionOptionDto(Guid.NewGuid(), "pg_core_dev", "DEV", "localhost", 5432, "iats", true)]);
        schemaService.Setup(s => s.GetSchemasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var controller = new WabMetadataUiController(catalog.Object, schemaService.Object, provisioner.Object);

        var result = await controller.Index(category: "Numeric");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Index");
        var model = view.Model.Should().BeOfType<WabMetadataIndexViewModel>().Subject;
        model.SchemaName.Should().Be("wab_meta");
        model.IsProvisioned.Should().BeTrue();
        model.DataTypes.Should().HaveCount(7);
        model.Connections.Should().ContainSingle(c => c.ConnectionName == "pg_core_dev");
        model.SelectedCategory.Should().Be("Numeric");
    }
}
