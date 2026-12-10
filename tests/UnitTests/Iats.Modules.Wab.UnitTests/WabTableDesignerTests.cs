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
}
