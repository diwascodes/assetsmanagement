using FluentAssertions;
using Iats.Modules.Wab.Api.Controllers;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace Iats.Modules.Wab.UnitTests;

public class WabSchemaServiceTests
{
    [Theory]
    [InlineData("app_sales", true)]
    [InlineData("app_hr_2", true)]
    [InlineData("AppSales", false)]
    [InlineData("1app", false)]
    [InlineData("pg_custom", false)]
    [InlineData("wab_meta", false)]
    [InlineData("information_schema", false)]
    [InlineData("", false)]
    public void IsValidSchemaName_ValidatesPostgreSqlAndReservedRules(string name, bool expected)
    {
        WabIdentifierRules.IsValidSchemaName(name, out _).Should().Be(expected);
    }

    [Fact]
    public async Task CreateSchemaAsync_WhenNoConnectionExists_SeedsDefaultDevConnectionAndCreatesPhysicalAndMetadataSchema()
    {
        var devEnv = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var repo = new Mock<IWabSchemaRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var defaultConnProvider = new Mock<IWabDefaultConnectionProvider>();

        WabDatabaseConnection? addedConnection = null;
        WabSchema? addedSchema = null;

        repo.Setup(r => r.GetConnectionsAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        repo.Setup(r => r.GetEnvironmentByCodeAsync("DEV", It.IsAny<CancellationToken>()))
            .ReturnsAsync(devEnv);
        repo.Setup(r => r.AddConnectionAsync(It.IsAny<WabDatabaseConnection>(), It.IsAny<CancellationToken>()))
            .Callback<WabDatabaseConnection, CancellationToken>((c, _) => addedConnection = c)
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetConnectionByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => addedConnection);
        repo.Setup(r => r.SchemaExistsAsync(It.IsAny<Guid>(), "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repo.Setup(r => r.AddSchemaAsync(It.IsAny<WabSchema>(), It.IsAny<CancellationToken>()))
            .Callback<WabSchema, CancellationToken>((s, _) => addedSchema = s)
            .Returns(Task.CompletedTask);

        defaultConnProvider.Setup(p => p.GetDefaultDevConnectionMetadata())
            .Returns(new WabDefaultConnectionMetadata("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default"));

        executor.Setup(e => e.CreateSchemaIfNotExistsAsync(It.IsAny<WabDatabaseConnection>(), "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var sut = new WabSchemaService(repo.Object, executor.Object, defaultConnProvider.Object);

        var result = await sut.CreateSchemaAsync(
            new CreateWabSchemaRequest(null, "app_sales", "Sales & Order Management", "Sales Application", "Sales tables", CreatePhysicalSchema: true),
            createdBy: "admin@iats.local");

        result.IsSuccess.Should().BeTrue();
        result.Value.PhysicalSchemaCreated.Should().BeTrue();
        result.Value.Schema.SchemaName.Should().Be("app_sales");
        result.Value.Schema.ConnectionName.Should().Be("pg_core_dev");
        addedConnection.Should().NotBeNull();
        addedSchema.Should().NotBeNull();
        repo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task CreateSchemaAsync_WhenDuplicateSchema_ReturnsConflictWithoutExecutingDdl()
    {
        var devEnv = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(devEnv.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var repo = new Mock<IWabSchemaRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var defaultConnProvider = new Mock<IWabDefaultConnectionProvider>();

        repo.Setup(r => r.GetConnectionByIdAsync(conn.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conn);
        repo.Setup(r => r.SchemaExistsAsync(conn.Id, "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var sut = new WabSchemaService(repo.Object, executor.Object, defaultConnProvider.Object);

        var result = await sut.CreateSchemaAsync(
            new CreateWabSchemaRequest(conn.Id, "app_sales", "Sales", "Sales", null, CreatePhysicalSchema: true));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        executor.Verify(e => e.CreateSchemaIfNotExistsAsync(It.IsAny<WabDatabaseConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateSchemaAsync_WhenPhysicalDdlFails_DoesNotPersistMetadata()
    {
        var devEnv = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(devEnv.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var repo = new Mock<IWabSchemaRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var defaultConnProvider = new Mock<IWabDefaultConnectionProvider>();

        repo.Setup(r => r.GetConnectionByIdAsync(conn.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conn);
        repo.Setup(r => r.SchemaExistsAsync(conn.Id, "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        executor.Setup(e => e.CreateSchemaIfNotExistsAsync(conn, "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(new Error("wab.ddl.execution_failed", "Connection refused")));

        var sut = new WabSchemaService(repo.Object, executor.Object, defaultConnProvider.Object);

        var result = await sut.CreateSchemaAsync(
            new CreateWabSchemaRequest(conn.Id, "app_sales", "Sales", "Sales", null, CreatePhysicalSchema: true));

        result.IsFailure.Should().BeTrue();
        repo.Verify(r => r.AddSchemaAsync(It.IsAny<WabSchema>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WabMetadataUiController_CreateSchemaAjax_ReturnsConflictOnError()
    {
        var catalog = new Mock<IWabMetadataCatalogService>();
        var schemaService = new Mock<IWabSchemaService>();
        var provisioner = new Mock<IWabSchemaProvisioner>();

        schemaService.Setup(s => s.CreateSchemaAsync(It.IsAny<CreateWabSchemaRequest>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<CreateWabSchemaResultDto>(Error.Conflict("wab.schema.duplicate", "Already exists")));

        var controller = new WabMetadataUiController(catalog.Object, schemaService.Object, provisioner.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            },
            TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>())
        };
        controller.Request.Headers.XRequestedWith = "XMLHttpRequest";

        var result = await controller.CreateSchema(
            new CreateWabSchemaFormModel { SchemaName = "app_sales", DisplayName = "Sales", ApplicationModule = "Sales" },
            CancellationToken.None);

        var obj = result.Should().BeOfType<ObjectResult>().Subject;
        obj.StatusCode.Should().Be(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task EnsurePublicSchemaAsync_WhenMissing_RegistersPublicMetadataWithoutPhysicalDdl()
    {
        var devEnv = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(devEnv.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var repo = new Mock<IWabSchemaRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var defaultConnProvider = new Mock<IWabDefaultConnectionProvider>();

        repo.Setup(r => r.GetSchemasAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        repo.Setup(r => r.GetConnectionsAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync([conn]);
        repo.Setup(r => r.SchemaExistsAsync(conn.Id, "public", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var sut = new WabSchemaService(repo.Object, executor.Object, defaultConnProvider.Object);

        var result = await sut.EnsurePublicSchemaAsync("admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.SchemaName.Should().Be("public");
        executor.Verify(e => e.CreateSchemaIfNotExistsAsync(It.IsAny<WabDatabaseConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        repo.Verify(r => r.AddSchemaAsync(It.Is<WabSchema>(s => s.SchemaName == "public"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
