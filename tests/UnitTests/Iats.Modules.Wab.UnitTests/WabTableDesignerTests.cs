using FluentAssertions;
using Iats.Modules.Wab.Api.Controllers;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace Iats.Modules.Wab.UnitTests;

public class WabTableDesignerTests
{
    [Fact]
    public void DdlGenerator_GeneratesCreateTableWithIdentityFkAndComment()
    {
        var byName = WabSeedCatalog.GetDataTypes().ToDictionary(dt => dt.TypeName);

        var cols = new List<(string, string, WabDataType?, int?, int?, int?, bool, bool, string?, bool, bool, string?, string, bool)>
        {
            ("order_id", "BIGINT", byName["BIGINT"], null, null, null, true, false, null, false, true, null, "ALWAYS", true),
            ("customer_id", "UUID", byName["UUID"], null, null, null, false, true, "app_sales.customers(customer_id) ON DELETE RESTRICT ON UPDATE CASCADE", false, false, null, "NONE", true),
            ("order_total", "NUMERIC", byName["NUMERIC"], null, 12, 2, false, false, null, false, false, "0.00", "NONE", true),
            ("status", "VARCHAR", byName["VARCHAR"], 50, null, null, false, false, null, false, false, "'pending'", "NONE", true)
        };

        var result = WabPostgreSqlDdlGenerator.ValidateAndGenerateDdl(
            "app_sales",
            "pg_core_dev",
            "sales_orders",
            "Sales Application",
            "Customer sales orders",
            "Draft",
            "v1.0",
            cols);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
        result.GeneratedDdl.Should().Contain("CREATE TABLE app_sales.sales_orders (");
        result.GeneratedDdl.Should().Contain("order_id BIGINT GENERATED ALWAYS AS IDENTITY NOT NULL,");
        result.GeneratedDdl.Should().Contain("customer_id UUID NOT NULL REFERENCES app_sales.customers(customer_id) ON DELETE RESTRICT ON UPDATE CASCADE,");
        result.GeneratedDdl.Should().Contain("order_total NUMERIC(12, 2) NOT NULL DEFAULT 0.00,");
        result.GeneratedDdl.Should().Contain("status VARCHAR(50) NOT NULL DEFAULT 'pending',");
        result.GeneratedDdl.Should().Contain("CONSTRAINT pk_sales_orders PRIMARY KEY (order_id)");
        result.GeneratedDdl.Should().Contain("COMMENT ON TABLE app_sales.sales_orders IS 'Customer sales orders';");
    }

    [Fact]
    public void DdlGenerator_RejectsMissingPkAndInvalidFkAndInvalidIdentity()
    {
        var byName = WabSeedCatalog.GetDataTypes().ToDictionary(dt => dt.TypeName);

        var cols = new List<(string, string, WabDataType?, int?, int?, int?, bool, bool, string?, bool, bool, string?, string, bool)>
        {
            ("customer_id", "UUID", byName["UUID"], null, null, null, false, true, "", false, false, null, "ALWAYS", true)
        };

        var result = WabPostgreSqlDdlGenerator.ValidateAndGenerateDdl(
            "app_sales",
            "pg_core_dev",
            "bad_table",
            "Sales",
            null,
            "Draft",
            "v1.0",
            cols);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("BR-003"));
        result.Errors.Should().Contain(e => e.Contains("IDENTITY is not supported"));
        result.Errors.Should().Contain(e => e.Contains("must specify a target reference"));
    }

    [Fact]
    public async Task ExecuteCreateTableDdlAsync_ExecutesDdlAndMarksTableCreated()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "app_sales", "Sales", "Sales App");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "customers", "Customers", "Sales App", description: "Customer master");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.ExecuteDdlAsync(conn, It.IsAny<string>(), "app_sales", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.ExecuteCreateTableDdlAsync(table.Id, executedBy: "admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Created");
        table.Status.Should().Be("Created");
        repo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WabTableDesignerUiController_Index_PopulatesViewModelWithReferenceTables()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var schemaService = new Mock<IWabSchemaService>();
        var catalogService = new Mock<IWabMetadataCatalogService>();

        var refTables = new List<WabReferenceTableOptionDto>
        {
            new(Guid.NewGuid(), "app_sales", "customers", "Customers", "app_sales.customers",
                [new WabReferenceColumnOptionDto("customer_id", "UUID", true, true)])
        };

        tableService.Setup(s => s.GetTablesAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(refTables);
        schemaService.Setup(s => s.GetSchemasAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        catalogService.Setup(s => s.GetDataTypesAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, schemaService.Object, catalogService.Object);

        var actionResult = await controller.Index();

        var view = actionResult.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Index");
        var model = view.Model.Should().BeOfType<WabTableDesignerIndexViewModel>().Subject;
        model.ReferenceTables.Should().ContainSingle(r => r.QualifiedName == "app_sales.customers");
    }

    [Fact]
    public async Task GetReferenceTableOptionsAsync_MergesWabAndCrossSchemaPhysicalTables()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var salesSchema = new WabSchema(conn.Id, "app_sales", "Sales", "Sales App");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(salesSchema, conn);

        var activeTable = new WabTable(salesSchema.Id, "sales_orders", "Sales Orders", "Sales App");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(activeTable, salesSchema);

        var wabCustomerTable = new WabTable(salesSchema.Id, "customers", "Customers", "Sales App");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(wabCustomerTable, salesSchema);
        var uuidType = WabSeedCatalog.GetDataTypes().Single(d => d.TypeName == "UUID");
        var pkCol = new WabColumn(wabCustomerTable.Id, uuidType.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false);
        typeof(WabColumn).GetProperty(nameof(WabColumn.DataType))!.SetValue(pkCol, uuidType);
        wabCustomerTable.Columns.Add(pkCol);

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTablesAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([activeTable, wabCustomerTable]);

        executor.Setup(e => e.GetPhysicalReferenceTablesAsync(conn, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabReferenceTableOptionDto(Guid.Empty, "app_sales", "sales_orders", "DB table (app_sales)", "app_sales.sales_orders",
                    [new WabReferenceColumnOptionDto("id", "BIGINT", true, false)]),
                new WabReferenceTableOptionDto(Guid.Empty, "app_sales", "customers", "DB table (app_sales)", "app_sales.customers",
                    [new WabReferenceColumnOptionDto("id", "UUID", true, false)]),
                new WabReferenceTableOptionDto(Guid.Empty, "assets", "assets", "DB table (assets)", "assets.assets",
                    [new WabReferenceColumnOptionDto("id", "UUID", true, false)])
            ]);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var options = await sut.GetReferenceTableOptionsAsync(activeTable.Id);

        options.Should().HaveCount(2);
        options.Should().ContainSingle(o => o.QualifiedName == "app_sales.customers" && o.DisplayName == "Customers");
        options.Should().ContainSingle(o => o.QualifiedName == "assets.assets" && o.SchemaName == "assets");
        options.Should().NotContain(o => o.QualifiedName == "app_sales.sales_orders");
    }

    [Fact]
    public async Task ExecuteCreateTableDdlAsync_WhenTableAlreadyExistsInPostgreSql_ExecutesAlterAddColumn()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "app_assets", "Assets", "Assets App");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "tbl_laptop", "Laptop", "Assets App", description: "Laptop inventory");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var uuid = dataTypes.Single(d => d.TypeName == "UUID");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));
        table.Columns.Add(new WabColumn(table.Id, uuid.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "assets.assets(id) ON DELETE RESTRICT ON UPDATE CASCADE", isNullable: true));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.GetExistingTableColumnsAsync(conn, "app_assets", "tbl_laptop", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["id"]);
        executor.Setup(e => e.ExecuteDdlAsync(
                conn,
                It.Is<string>(sql => sql.Contains("ALTER TABLE app_assets.tbl_laptop ADD COLUMN IF NOT EXISTS asset_id UUID REFERENCES assets.assets(id)")),
                "app_assets",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.ExecuteCreateTableDdlAsync(table.Id, executedBy: "admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.Message.Should().Contain("added 1 new column(s)");
        result.Value.ExecutedDdl.Should().Contain("ALTER TABLE app_assets.tbl_laptop ADD COLUMN IF NOT EXISTS asset_id");
        executor.Verify(e => e.ExecuteDdlAsync(conn, It.IsAny<string>(), "app_assets", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveTableRecordAsync_ValidatesAndInsertsIntoCreatedTable()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "app_assets", "Assets", "Assets App");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "tbl_laptop", "Laptop", "Assets App");
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        table.Columns.Add(new WabColumn(table.Id, varchar.Id, 2, "serial_no", "Serial Number", length: 100, isNullable: false, inForm: true));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "app_assets",
                "tbl_laptop",
                It.Is<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(v => v.Count == 1 && v[0].Column.ColumnName == "serial_no" && v[0].RawValue == "SN-001"),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "1", ["serial_no"] = "SN-001" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var missing = await sut.SaveTableRecordAsync(table.Id, new SaveWabTableRecordRequest(new Dictionary<string, string?>()));
        missing.IsFailure.Should().BeTrue();
        missing.Error.Code.Should().Be("wab.record.required_field");

        var saved = await sut.SaveTableRecordAsync(table.Id, new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["serial_no"] = "SN-001" }));
        saved.IsSuccess.Should().BeTrue();
        saved.Value.SavedRow["serial_no"].Should().Be("SN-001");
    }

    [Fact]
    public async Task WabTableFormDesignerUiController_Index_FiltersGeneratedTablesAndLoadsLookups()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var createdId = Guid.NewGuid();
        var draftId = Guid.NewGuid();

        tableService.Setup(s => s.GetTablesAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(draftId, Guid.NewGuid(), "app_assets", "pg_core_dev", "DEV", "draft_tbl", "Draft", "Assets", "Transactional", "Draft", "v1.0", 1, DateTimeOffset.UtcNow),
                new WabTableSummaryDto(createdId, Guid.NewGuid(), "app_assets", "pg_core_dev", "DEV", "tbl_laptop", "Laptop", "Assets", "Transactional", "Created", "v1.0", 2, DateTimeOffset.UtcNow)
            ]);

        var detail = new WabTableDetailDto(
            createdId, Guid.NewGuid(), "app_assets", Guid.NewGuid(), "pg_core_dev", "DEV",
            "tbl_laptop", "Laptop", "Assets", "Transactional", null, true, "Created", "v1.0", true, DateTimeOffset.UtcNow,
            [
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "BIGINT", 1, "id", "ID", null, null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "UUID", 2, "asset_id", "Asset", null, null, null, null, false, true, "assets.assets(id) ON DELETE RESTRICT", false, false, null, "NONE", true, true, true)
            ],
            new WabValidationResultDto(true, [], [], ""));

        tableService.Setup(s => s.GetTableDetailAsync(createdId, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        tableService.Setup(s => s.GetReferenceSampleRowsAsync("assets", "assets", "id", createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabReferenceSampleRowDto("11111111-1111-1111-1111-111111111111", "Laptop A (1111)")]);
        tableService.Setup(s => s.GetTableRecordsAsync(createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(["id", "asset_id"], [])));

        var controller = new WabTableFormDesignerUiController(tableService.Object);
        var result = await controller.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Index");
        var model = view.Model.Should().BeOfType<WabTableFormDesignerViewModel>().Subject;
        model.GeneratedTables.Should().ContainSingle(t => t.Id == createdId);
        model.FormFields.Should().ContainSingle(f => f.ColumnName == "asset_id");
        model.ForeignKeyLookups["asset_id"].Should().ContainSingle(r => r.DisplayLabel == "Laptop A (1111)");
    }

    [Fact]
    public async Task CreateDraftTableAsync_DefaultsApplicationModuleFromSchemaAndTableTypeToTransactional()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "app_sales", "Sales", "Sales Module");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        WabTable? captured = null;

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetSchemaWithConnectionAsync(schema.Id, It.IsAny<CancellationToken>())).ReturnsAsync(schema);
        repo.Setup(r => r.TableExistsAsync(schema.Id, "sales_orders", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddTableAsync(It.IsAny<WabTable>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, CancellationToken>((t, _) =>
            {
                typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(t, schema);
                captured = t;
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => captured);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            schema.Id,
            "sales_orders",
            "Sales Orders",
            Description: "Customer orders"));

        result.IsSuccess.Should().BeTrue();
        result.Value.ApplicationModule.Should().Be("Sales Module");
        result.Value.TableType.Should().Be("Transactional");
        result.Value.Description.Should().Be("Customer orders");
    }

    [Fact]
    public async Task WabTableDesignerUiController_Index_MapsGeneralTabToCombinedColumnsTab()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var schemaService = new Mock<IWabSchemaService>();
        var catalogService = new Mock<IWabMetadataCatalogService>();

        tableService.Setup(s => s.GetTablesAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        schemaService.Setup(s => s.GetSchemasAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        catalogService.Setup(s => s.GetDataTypesAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, schemaService.Object, catalogService.Object);

        var actionResult = await controller.Index(tab: "general");

        var view = actionResult.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<WabTableDesignerIndexViewModel>().Subject;
        model.ActiveTab.Should().Be("columns");
    }

    [Fact]
    public async Task WabTableDesignerUiController_GetTableDetail_ReturnsOkOrNotFound()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var schemaService = new Mock<IWabSchemaService>();
        var catalogService = new Mock<IWabMetadataCatalogService>();
        var tableId = Guid.NewGuid();

        var detail = new WabTableDetailDto(
            tableId, Guid.NewGuid(), "app_assets", Guid.NewGuid(), "pg_core_dev", "DEV",
            "tbl_laptop", "Laptop", "Assets", "Transactional", null, true, "Draft", "v1.0", true, DateTimeOffset.UtcNow,
            [], new WabValidationResultDto(false, [], [], ""));

        tableService.Setup(s => s.GetTableDetailAsync(tableId, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(tableId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, schemaService.Object, catalogService.Object);

        var okResult = await controller.GetTableDetail(tableId, CancellationToken.None);
        okResult.Should().BeOfType<OkObjectResult>();

        var notFoundResult = await controller.GetTableDetail(Guid.NewGuid(), CancellationToken.None);
        notFoundResult.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsDisplayNameAndFilteringSortingEncryptionFlags()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "app_assets", "Assets", "Assets App");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "tbl_laptop", "Laptop", "Assets App");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetSchemaWithConnectionAsync(schema.Id, It.IsAny<CancellationToken>())).ReturnsAsync(schema);
        repo.Setup(r => r.TableExistsAsync(schema.Id, "tbl_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.ReplaceColumnsAsync(table, It.IsAny<IReadOnlyList<WabColumn>>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, IReadOnlyList<WabColumn>, CancellationToken>((t, cols, _) =>
            {
                t.Columns.Clear();
                foreach (var c in cols) t.Columns.Add(c);
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var request = new SaveWabTableDraftRequest(
            schema.Id,
            "tbl_laptop",
            "Laptop",
            "Assets App",
            "Transactional",
            "Draft",
            "Laptop inventory",
            AuditEnabled: true,
            [
                new SaveWabColumnRequest(null, "id", "Primary ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "serial_no", "Serial Number", null, "VARCHAR", 100, null, null, false, false, null, false, true, null, "NONE", true, true, true, IsFilterable: true, IsSortable: true, IsEncrypted: true)
            ]);

        var result = await sut.SaveDraftAsync(table.Id, request, updatedBy: "admin");

        result.IsSuccess.Should().BeTrue();
        var serialCol = result.Value.Columns.Single(c => c.ColumnName == "serial_no");
        serialCol.DisplayName.Should().Be("Serial Number");
        serialCol.IsFilterable.Should().BeTrue();
        serialCol.IsSortable.Should().BeTrue();
        serialCol.IsEncrypted.Should().BeTrue();

        var idCol = result.Value.Columns.Single(c => c.ColumnName == "id");
        idCol.DisplayName.Should().Be("Primary ID");
        idCol.IsFilterable.Should().BeFalse();
        idCol.IsSortable.Should().BeFalse();
        idCol.IsEncrypted.Should().BeFalse();
    }

    [Fact]
    public async Task CreateDraftTableAsync_WithNullSchemaId_ResolvesPublicSchemaAndPersistsIsLookup()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var publicSchema = new WabSchema(conn.Id, "public", "Public", "General");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(publicSchema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        WabTable? captured = null;

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetSchemaByNameWithConnectionAsync("public", It.IsAny<CancellationToken>())).ReturnsAsync(publicSchema);
        repo.Setup(r => r.TableExistsAsync(publicSchema.Id, "asset_statuses", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddTableAsync(It.IsAny<WabTable>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, CancellationToken>((t, _) =>
            {
                typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(t, publicSchema);
                captured = t;
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => captured);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            SchemaId: null,
            TableName: "asset_statuses",
            DisplayName: "Asset Statuses",
            IsLookup: true));

        result.IsSuccess.Should().BeTrue();
        result.Value.SchemaName.Should().Be("public");
        result.Value.IsLookup.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateTableRecordAsync_ValidatesAndUpdatesExistingRow()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "public", "Public", "General");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "asset_statuses", "Asset Statuses", "General", isLookup: true);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        table.Columns.Add(new WabColumn(table.Id, varchar.Id, 2, "name", "Name", length: 100, isNullable: false, inForm: true));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.UpdateTableRecordAsync(
                conn,
                "public",
                "asset_statuses",
                It.Is<WabColumnDto>(c => c.ColumnName == "id"),
                "42",
                It.Is<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(v => v.Count == 1 && v[0].Column.ColumnName == "name" && v[0].RawValue == "Retired"),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "42", ["name"] = "Retired" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.UpdateTableRecordAsync(
            table.Id,
            new UpdateWabTableRecordRequest("42", new Dictionary<string, string?> { ["name"] = "Retired" }));

        result.IsSuccess.Should().BeTrue();
        result.Value.SavedRow["name"].Should().Be("Retired");
    }

    [Fact]
    public async Task WabLookupUiController_Index_FiltersOnlyCreatedLookupTables()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var lookupCreatedId = Guid.NewGuid();
        var mainCreatedId = Guid.NewGuid();
        var lookupDraftId = Guid.NewGuid();

        tableService.Setup(s => s.GetTablesAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(mainCreatedId, Guid.NewGuid(), "public", "pg_core_dev", "DEV", "assets", "Assets", "General", "Transactional", "Created", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: false),
                new WabTableSummaryDto(lookupDraftId, Guid.NewGuid(), "public", "pg_core_dev", "DEV", "draft_lkp", "Draft Lookup", "General", "Reference", "Draft", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: true),
                new WabTableSummaryDto(lookupCreatedId, Guid.NewGuid(), "public", "pg_core_dev", "DEV", "asset_statuses", "Asset Statuses", "General", "Reference", "Created", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: true)
            ]);

        var detail = new WabTableDetailDto(
            lookupCreatedId, Guid.NewGuid(), "public", Guid.NewGuid(), "pg_core_dev", "DEV",
            "asset_statuses", "Asset Statuses", "General", "Reference", null, true, "Created", "v1.0", true, DateTimeOffset.UtcNow,
            [
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "BIGINT", 1, "id", "ID", null, null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "VARCHAR", 2, "name", "Name", null, 100, null, null, false, false, null, false, false, null, "NONE", true, true, true)
            ],
            new WabValidationResultDto(true, [], [], ""),
            IsLookup: true);

        tableService.Setup(s => s.GetTableDetailAsync(lookupCreatedId, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        tableService.Setup(s => s.GetLookupRecordsAsync(lookupCreatedId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(
                ["id", "name"],
                [new Dictionary<string, string?> { ["id"] = "1", ["name"] = "Active" }])));

        var controller = new WabLookupUiController(tableService.Object);
        var result = await controller.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Index");
        var model = view.Model.Should().BeOfType<WabLookupIndexViewModel>().Subject;
        model.LookupTables.Should().ContainSingle(t => t.Id == lookupCreatedId);
        model.PrimaryKeyColumn.Should().Be("id");
        model.Records.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsCascadeChain_AndRejectsCyclesOrUnknownParent()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "public", "Public", "Assets");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "it_asset_laptop", "IT Asset Laptop", "Assets");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetSchemaWithConnectionAsync(schema.Id, It.IsAny<CancellationToken>())).ReturnsAsync(schema);
        repo.Setup(r => r.TableExistsAsync(schema.Id, "it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.ReplaceColumnsAsync(table, It.IsAny<IReadOnlyList<WabColumn>>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, IReadOnlyList<WabColumn>, CancellationToken>((t, cols, _) =>
            {
                t.Columns.Clear();
                foreach (var c in cols) t.Columns.Add(c);
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var validRequest = new SaveWabTableDraftRequest(
            schema.Id,
            "it_asset_laptop",
            "IT Asset Laptop",
            "Assets",
            "Transactional",
            "Draft",
            "Laptop inventory",
            AuditEnabled: true,
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "location_id", "Location", null, "INTEGER", null, null, null, false, true, "public.asset_location(id) ON DELETE RESTRICT ON UPDATE CASCADE", true, false, null, "NONE", true, true, true),
                new SaveWabColumnRequest(null, "building_id", "Building", null, "INTEGER", null, null, null, false, true, "public.asset_building(id) ON DELETE RESTRICT ON UPDATE CASCADE", true, false, null, "NONE", true, true, true, ParentColumnName: "location_id", CascadeFilterColumn: "location_id"),
                new SaveWabColumnRequest(null, "floor_id", "Floor", null, "INTEGER", null, null, null, false, true, "public.asset_floor(id) ON DELETE RESTRICT ON UPDATE CASCADE", true, false, null, "NONE", true, true, true, ParentColumnName: "building_id", CascadeFilterColumn: "building_id"),
                new SaveWabColumnRequest(null, "room_id", "Room", null, "INTEGER", null, null, null, false, true, "public.asset_room(id) ON DELETE RESTRICT ON UPDATE CASCADE", true, false, null, "NONE", true, true, true, ParentColumnName: "floor_id", CascadeFilterColumn: "floor_id")
            ]);

        var validResult = await sut.SaveDraftAsync(table.Id, validRequest, "admin");
        validResult.IsSuccess.Should().BeTrue();
        var buildingCol = validResult.Value.Columns.Single(c => c.ColumnName == "building_id");
        buildingCol.ParentColumnName.Should().Be("location_id");
        buildingCol.CascadeFilterColumn.Should().Be("location_id");

        var missingParentRequest = validRequest with
        {
            Columns =
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "building_id", "Building", null, "INTEGER", null, null, null, false, true, "public.asset_building(id)", true, false, null, "NONE", true, true, true, ParentColumnName: "unknown_col", CascadeFilterColumn: "location_id")
            ]
        };
        var missingParentResult = await sut.SaveDraftAsync(table.Id, missingParentRequest, "admin");
        missingParentResult.IsFailure.Should().BeTrue();
        missingParentResult.Error.Code.Should().Be("wab.table.invalid_cascade");

        var cycleRequest = validRequest with
        {
            Columns =
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "location_id", "Location", null, "INTEGER", null, null, null, false, true, "public.asset_location(id)", true, false, null, "NONE", true, true, true, ParentColumnName: "building_id", CascadeFilterColumn: "id"),
                new SaveWabColumnRequest(null, "building_id", "Building", null, "INTEGER", null, null, null, false, true, "public.asset_building(id)", true, false, null, "NONE", true, true, true, ParentColumnName: "location_id", CascadeFilterColumn: "location_id")
            ]
        };
        var cycleResult = await sut.SaveDraftAsync(table.Id, cycleRequest, "admin");
        cycleResult.IsFailure.Should().BeTrue();
        cycleResult.Error.Code.Should().Be("wab.table.invalid_cascade");
        cycleResult.Error.Message.Should().Contain("Circular cascade dependency");
    }

    [Fact]
    public async Task GetFormCascadeLookupRowsAsync_FiltersByParentValueAndReturnsEmptyWhenParentMissing()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "public", "Public", "Assets");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);

        var table = new WabTable(schema.Id, "it_asset_laptop", "IT Asset Laptop", "Assets");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var intType = dataTypes.Single(d => d.TypeName == "INTEGER");
        table.Columns.Add(new WabColumn(
            table.Id, intType.Id, 1, "building_id", "Building",
            isForeignKey: true, fkReference: "public.asset_building(id) ON DELETE RESTRICT",
            parentColumnName: "location_id", cascadeFilterColumn: "location_id"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        executor.Setup(e => e.GetFilteredReferenceRowsAsync(
                "public", "asset_building", "id", "location_id", "5", 200, conn, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabReferenceSampleRowDto("12", "HQ Building A (12)")]);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var emptyWhenNoParent = await sut.GetFormCascadeLookupRowsAsync(table.Id, "building_id", null);
        emptyWhenNoParent.Should().BeEmpty();

        var filtered = await sut.GetFormCascadeLookupRowsAsync(table.Id, "building_id", "5");
        filtered.Should().ContainSingle(r => r.KeyValue == "12" && r.DisplayLabel == "HQ Building A (12)");
    }

    [Fact]
    public async Task SaveTableRecordAsync_RejectsMismatchedCascadeParentChildValues()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "public", "Public", "Assets");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);
        typeof(WabDatabaseConnection).GetProperty(nameof(WabDatabaseConnection.Environment))!.SetValue(conn, env);

        var table = new WabTable(schema.Id, "it_asset_laptop", "IT Asset Laptop", "Assets");
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var intType = dataTypes.Single(d => d.TypeName == "INTEGER");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        table.Columns.Add(new WabColumn(table.Id, intType.Id, 2, "location_id", "Location", isForeignKey: true, fkReference: "public.asset_location(id)", isNullable: true, inForm: true));
        table.Columns.Add(new WabColumn(table.Id, intType.Id, 3, "building_id", "Building", isForeignKey: true, fkReference: "public.asset_building(id)", isNullable: true, inForm: true, parentColumnName: "location_id", cascadeFilterColumn: "location_id"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.HasMatchingReferenceRowAsync(
                "public", "asset_building", "id", "99", "location_id", "1", conn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var missingParent = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["building_id"] = "99" }));
        missingParent.IsFailure.Should().BeTrue();
        missingParent.Error.Code.Should().Be("wab.record.cascade_parent_required");

        var mismatch = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["location_id"] = "1", ["building_id"] = "99" }));
        mismatch.IsFailure.Should().BeTrue();
        mismatch.Error.Code.Should().Be("wab.record.cascade_mismatch");
    }

    [Fact]
    public async Task WabTableFormDesignerUiController_SkipsPreloadingChildCascadeLookups_AndServesCascadeOptions()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var createdId = Guid.NewGuid();

        tableService.Setup(s => s.GetTablesAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(createdId, Guid.NewGuid(), "public", "pg_core_dev", "DEV", "it_asset_laptop", "IT Asset Laptop", "Assets", "Transactional", "Created", "v1.0", 3, DateTimeOffset.UtcNow)
            ]);

        var detail = new WabTableDetailDto(
            createdId, Guid.NewGuid(), "public", Guid.NewGuid(), "pg_core_dev", "DEV",
            "it_asset_laptop", "IT Asset Laptop", "Assets", "Transactional", null, true, "Created", "v1.0", true, DateTimeOffset.UtcNow,
            [
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "BIGINT", 1, "id", "ID", null, null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "INTEGER", 2, "location_id", "Location", null, null, null, null, false, true, "public.asset_location(id)", true, false, null, "NONE", true, true, true),
                new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "INTEGER", 3, "building_id", "Building", null, null, null, null, false, true, "public.asset_building(id)", true, false, null, "NONE", true, true, true, ParentColumnName: "location_id", CascadeFilterColumn: "location_id")
            ],
            new WabValidationResultDto(true, [], [], ""));

        tableService.Setup(s => s.GetTableDetailAsync(createdId, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        tableService.Setup(s => s.GetReferenceSampleRowsAsync("public", "asset_location", "id", createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabReferenceSampleRowDto("1", "HQ (1)")]);
        tableService.Setup(s => s.GetTableRecordsAsync(createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(["id", "location_id", "building_id"], [])));
        tableService.Setup(s => s.GetFormCascadeLookupRowsAsync(createdId, "building_id", "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabReferenceSampleRowDto("10", "Main Wing (10)")]);

        var controller = new WabTableFormDesignerUiController(tableService.Object);

        var viewResult = (await controller.Index()).Should().BeOfType<ViewResult>().Subject;
        var model = viewResult.Model.Should().BeOfType<WabTableFormDesignerViewModel>().Subject;
        model.ForeignKeyLookups.Should().ContainKey("location_id");
        model.ForeignKeyLookups.Should().NotContainKey("building_id");

        var cascadeResp = await controller.CascadeOptions(createdId, "building_id", "1");
        var ok = cascadeResp.Should().BeOfType<OkObjectResult>().Subject;
        var rows = ok.Value.Should().BeAssignableTo<IReadOnlyList<WabReferenceSampleRowDto>>().Subject;
        rows.Should().ContainSingle(r => r.KeyValue == "10");
    }

    [Fact]
    public async Task GetCascadeFilterCandidatesAsync_SuggestsMatchingForeignKeyColumn()
    {
        var env = WabSeedCatalog.GetEnvironments().Single(e => e.Code == "DEV");
        var conn = new WabDatabaseConnection(env.Id, "pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var schema = new WabSchema(conn.Id, "public", "Public", "Assets");
        typeof(WabSchema).GetProperty(nameof(WabSchema.Connection))!.SetValue(schema, conn);

        var table = new WabTable(schema.Id, "it_asset_laptop", "IT Asset Laptop", "Assets");
        typeof(WabTable).GetProperty(nameof(WabTable.Schema))!.SetValue(table, schema);

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetTablesAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        executor.Setup(e => e.GetExistingTableColumnsAsync(conn, "public", "asset_building", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["id", "name", "location_id"]);
        executor.Setup(e => e.GetPhysicalForeignKeyLinksAsync("public", "asset_building", conn, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabPhysicalForeignKeyDto("location_id", "public", "asset_location", "id")]);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var candidates = await sut.GetCascadeFilterCandidatesAsync(
            "public",
            "asset_building",
            "public.asset_location(id) ON DELETE RESTRICT",
            table.Id);

        candidates.Should().HaveCount(3);
        candidates[0].ColumnName.Should().Be("location_id");
        candidates[0].IsSuggested.Should().BeTrue();
    }
}
