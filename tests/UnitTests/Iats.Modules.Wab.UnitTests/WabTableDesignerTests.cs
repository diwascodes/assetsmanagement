using FluentAssertions;
using Iats.Modules.Wab.Api.Controllers;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.Modules.Wab.Infrastructure;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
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
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("customers", "Customers", "Sales App", description: "Customer master", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.ExecuteDdlAsync(conn, It.IsAny<string>(), "public", It.IsAny<CancellationToken>()))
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
        var catalogService = new Mock<IWabMetadataCatalogService>();

        var refTables = new List<WabReferenceTableOptionDto>
        {
            new(Guid.NewGuid(), "public", "customers", "Customers", "public.customers",
                [new WabReferenceColumnOptionDto("customer_id", "UUID", true, true)])
        };

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(refTables);
        catalogService.Setup(s => s.GetDataTypesAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, catalogService.Object);

        var actionResult = await controller.Index();

        var view = actionResult.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Index");
        var model = view.Model.Should().BeOfType<WabTableDesignerIndexViewModel>().Subject;
        model.ReferenceTables.Should().ContainSingle(r => r.QualifiedName == "public.customers");
    }

    [Fact]
    public async Task GetReferenceTableOptionsAsync_MergesWabAndCrossSchemaPhysicalTables()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var activeTable = new WabTable("sales_orders", "Sales Orders", "Sales App", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(activeTable, conn);

        var wabCustomerTable = new WabTable("customers", "Customers", "Sales App", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(wabCustomerTable, conn);
        var uuidType = WabSeedCatalog.GetDataTypes().Single(d => d.TypeName == "UUID");
        var pkCol = new WabColumn(wabCustomerTable.Id, uuidType.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false);
        typeof(WabColumn).GetProperty(nameof(WabColumn.DataType))!.SetValue(pkCol, uuidType);
        wabCustomerTable.Columns.Add(pkCol);

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([activeTable, wabCustomerTable]);

        executor.Setup(e => e.GetPhysicalReferenceTablesAsync(conn, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabReferenceTableOptionDto(Guid.Empty, "public", "sales_orders", "DB table (public)", "public.sales_orders",
                    [new WabReferenceColumnOptionDto("id", "BIGINT", true, false)]),
                new WabReferenceTableOptionDto(Guid.Empty, "public", "customers", "DB table (public)", "public.customers",
                    [new WabReferenceColumnOptionDto("id", "UUID", true, false)]),
                new WabReferenceTableOptionDto(Guid.Empty, "assets", "assets", "DB table (assets)", "assets.assets",
                    [new WabReferenceColumnOptionDto("id", "UUID", true, false)])
            ]);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var options = await sut.GetReferenceTableOptionsAsync(activeTable.Id);

        options.Should().HaveCount(2);
        options.Should().ContainSingle(o => o.QualifiedName == "public.customers" && o.DisplayName == "Customers");
        options.Should().ContainSingle(o => o.QualifiedName == "assets.assets" && o.SchemaName == "assets");
        options.Should().NotContain(o => o.QualifiedName == "public.sales_orders");
    }

    [Fact]
    public async Task ExecuteCreateTableDdlAsync_WhenTableAlreadyExistsInPostgreSql_ExecutesAlterAddColumn()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("tbl_laptop", "Laptop", "Assets App", description: "Laptop inventory", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var uuid = dataTypes.Single(d => d.TypeName == "UUID");
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));
        table.Columns.Add(new WabColumn(table.Id, uuid.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "assets.assets(id) ON DELETE RESTRICT ON UPDATE CASCADE", isNullable: true));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.GetExistingTableColumnsAsync(conn, "public", "tbl_laptop", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["id"]);
        executor.Setup(e => e.ExecuteDdlAsync(
                conn,
                It.Is<string>(sql => sql.Contains("ALTER TABLE public.tbl_laptop ADD COLUMN IF NOT EXISTS asset_id UUID REFERENCES assets.assets(id)")),
                "public",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.ExecuteCreateTableDdlAsync(table.Id, executedBy: "admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.Message.Should().Contain("added 1 new column(s)");
        result.Value.ExecutedDdl.Should().Contain("ALTER TABLE public.tbl_laptop ADD COLUMN IF NOT EXISTS asset_id");
        executor.Verify(e => e.ExecuteDdlAsync(conn, It.IsAny<string>(), "public", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveTableRecordAsync_ValidatesAndInsertsIntoCreatedTable()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("tbl_laptop", "Laptop", "Assets App", connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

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
                "public",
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

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(draftId, "public", "pg_core_dev", "draft_tbl", "Draft", "Assets", "Transactional", "Draft", "v1.0", 1, DateTimeOffset.UtcNow),
                new WabTableSummaryDto(createdId, "public", "pg_core_dev", "tbl_laptop", "Laptop", "Assets", "Transactional", "Created", "v1.0", 2, DateTimeOffset.UtcNow)
            ]);

        var detail = new WabTableDetailDto(
            createdId, "public", Guid.NewGuid(), "pg_core_dev",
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
    public async Task CreateDraftTableAsync_DefaultsApplicationModuleToGeneralAndTableTypeToTransactional()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        WabTable? captured = null;

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetDefaultConnectionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(conn);
        repo.Setup(r => r.TableExistsAsync("sales_orders", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddTableAsync(It.IsAny<WabTable>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, CancellationToken>((t, _) =>
            {
                typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(t, conn);
                captured = t;
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => captured);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            "sales_orders",
            "Sales Orders",
            Description: "Customer orders"));

        result.IsSuccess.Should().BeTrue();
        result.Value.ApplicationModule.Should().Be("General");
        result.Value.TableType.Should().Be("Transactional");
        result.Value.Description.Should().Be("Customer orders");
        result.Value.SchemaName.Should().Be("public");
    }

    [Fact]
    public async Task WabTableDesignerUiController_Index_MapsGeneralTabToCombinedColumnsTab()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var catalogService = new Mock<IWabMetadataCatalogService>();

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        catalogService.Setup(s => s.GetDataTypesAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, catalogService.Object);

        var actionResult = await controller.Index(tab: "general");

        var view = actionResult.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<WabTableDesignerIndexViewModel>().Subject;
        model.ActiveTab.Should().Be("columns");
    }

    [Fact]
    public async Task WabTableDesignerUiController_GetTableDetail_ReturnsOkOrNotFound()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var catalogService = new Mock<IWabMetadataCatalogService>();
        var tableId = Guid.NewGuid();

        var detail = new WabTableDetailDto(
            tableId, "public", Guid.NewGuid(), "pg_core_dev",
            "tbl_laptop", "Laptop", "Assets", "Transactional", null, true, "Draft", "v1.0", true, DateTimeOffset.UtcNow,
            [], new WabValidationResultDto(false, [], [], ""));

        tableService.Setup(s => s.GetTableDetailAsync(tableId, It.IsAny<CancellationToken>())).ReturnsAsync(detail);
        tableService.Setup(s => s.GetReferenceTableOptionsAsync(tableId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var controller = new WabTableDesignerUiController(tableService.Object, catalogService.Object);

        var okResult = await controller.GetTableDetail(tableId, CancellationToken.None);
        okResult.Should().BeOfType<OkObjectResult>();

        var notFoundResult = await controller.GetTableDetail(Guid.NewGuid(), CancellationToken.None);
        notFoundResult.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsDisplayNameAndFilteringSortingEncryptionFlags()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("tbl_laptop", "Laptop", "Assets App", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("tbl_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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
    public async Task CreateDraftTableAsync_UsesPublicSchemaAndPersistsIsLookup()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        WabTable? captured = null;

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetDefaultConnectionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(conn);
        repo.Setup(r => r.TableExistsAsync("asset_statuses", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddTableAsync(It.IsAny<WabTable>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, CancellationToken>((t, _) =>
            {
                typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(t, conn);
                captured = t;
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => captured);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var result = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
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
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("asset_statuses", "Asset Statuses", "General", isLookup: true, connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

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

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(mainCreatedId, "public", "pg_core_dev", "assets", "Assets", "General", "Transactional", "Created", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: false),
                new WabTableSummaryDto(lookupDraftId, "public", "pg_core_dev", "draft_lkp", "Draft Lookup", "General", "Reference", "Draft", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: true),
                new WabTableSummaryDto(lookupCreatedId, "public", "pg_core_dev", "asset_statuses", "Asset Statuses", "General", "Reference", "Created", "v1.0", 2, DateTimeOffset.UtcNow, IsLookup: true)
            ]);

        var detail = new WabTableDetailDto(
            lookupCreatedId, "public", Guid.NewGuid(), "pg_core_dev",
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
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var intType = dataTypes.Single(d => d.TypeName == "INTEGER");
        table.Columns.Add(new WabColumn(
            table.Id, intType.Id, 1, "building_id", "Building",
            isForeignKey: true, fkReference: "public.asset_building(id) ON DELETE RESTRICT",
            parentColumnName: "location_id", cascadeFilterColumn: "location_id"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableWithColumnsAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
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
    public async Task GetFormCascadeLookupRowsAsync_WhenClientCancels_ReturnsEmptyGracefully()
    {
        var tableId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableWithColumnsAsync(tableId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var rows = await sut.GetFormCascadeLookupRowsAsync(tableId, "building_id", "5", cts.Token);
        rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveTableRecordAsync_RejectsMismatchedCascadeParentChildValues()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "Assets", connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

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

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(createdId, "public", "pg_core_dev", "it_asset_laptop", "IT Asset Laptop", "Assets", "Transactional", "Created", "v1.0", 3, DateTimeOffset.UtcNow)
            ]);

        var detail = new WabTableDetailDto(
            createdId, "public", Guid.NewGuid(), "pg_core_dev",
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
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetTablesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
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

    [Fact]
    public async Task SaveChildSectionAsync_ValidatesParentChildFk_AndPersistsSupportsUploadFlag()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");

        var parentTable = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(parentTable, conn);
        parentTable.Columns.Add(new WabColumn(parentTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));

        var childTable = new WabTable("it_asset_manual", "Manuals", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(childTable, conn);
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "public.it_asset_laptop(id) ON DELETE CASCADE"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableDetailAsync(parentTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(parentTable);
        repo.Setup(r => r.GetTableDetailAsync(childTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(childTable);
        repo.Setup(r => r.GetChildSectionsAsync(parentTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var invalidFk = await sut.SaveChildSectionAsync(
            parentTable.Id,
            new SaveWabChildSectionRequest(null, childTable.Id, "wrong_col", "Manuals", SupportsUpload: true));
        invalidFk.IsFailure.Should().BeTrue();
        invalidFk.Error.Code.Should().Be("wab.child_section.fk_mismatch");

        var valid = await sut.SaveChildSectionAsync(
            parentTable.Id,
            new SaveWabChildSectionRequest(null, childTable.Id, "asset_id", "Manuals", SupportsUpload: true, AllowMultipleFiles: true, MaxFileSizeMb: 15),
            "admin");
        valid.IsSuccess.Should().BeTrue();
        valid.Value.SupportsUpload.Should().BeTrue();
        valid.Value.AllowMultipleFiles.Should().BeTrue();
        valid.Value.MaxFileSizeMb.Should().Be(15);
        repo.Verify(r => r.AddChildSectionAsync(It.IsAny<WabChildSection>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UploadChildAttachmentsAsync_SupportsMultipleFiles_AndAutoCreatesChildRowsWhenChildKeyIsNull()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");

        var parentTable = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        parentTable.MarkCreated("admin");
        var childTable = new WabTable("it_asset_manual", "Manuals", "Assets", connectionId: conn.Id);
        childTable.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(childTable, conn);
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "public.it_asset_laptop(id)", isNullable: false, inForm: true));
        childTable.Columns.Add(new WabColumn(childTable.Id, varchar.Id, 3, "title", "Title", length: 100, isNullable: false, inForm: true));

        var section = new WabChildSection(parentTable.Id, childTable.Id, "asset_id", "Manuals", supportsUpload: true, allowMultipleFiles: true);
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var storage = new Mock<IWabFileStorageService>();

        repo.Setup(r => r.GetChildSectionAsync(section.Id, It.IsAny<CancellationToken>())).ReturnsAsync(section);
        repo.Setup(r => r.GetTableDetailAsync(childTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(childTable);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);

        var nextId = 100;
        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "public",
                "it_asset_manual",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var k = (++nextId).ToString();
                return Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = k });
            });

        storage.Setup(s => s.SaveAsync(
                childTable.Id,
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<long>(),
                It.IsAny<string?>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string _, string fileName, string ct, Stream _, long len, string? _, int _, CancellationToken _) =>
                Result.Success(new WabStoredFileResult($"stored_{fileName}", $"rel/{fileName}", ct, len)));

        var sut = new WabTableDesignerService(repo.Object, executor.Object, fileStorage: storage.Object);

        await using var ms1 = new MemoryStream([1, 2, 3]);
        await using var ms2 = new MemoryStream([4, 5, 6, 7]);
        var files = new List<WabUploadFileInput>
        {
            new("setup_guide.pdf", "application/pdf", 3, ms1),
            new("warranty.pdf", "application/pdf", 4, ms2)
        };

        var result = await sut.UploadChildAttachmentsAsync(parentTable.Id, section.Id, "42", null, files, "admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value.Select(a => a.OriginalFileName).Should().BeEquivalentTo(["setup_guide.pdf", "warranty.pdf"]);
        repo.Verify(r => r.AddRecordAttachmentAsync(It.IsAny<WabRecordAttachment>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task LocalWabFileStorageService_SavesReadsDeletes_AndRejectsInvalidExtensions()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "wab_upload_tests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Wab:UploadRootPath"] = tempDir })
                .Build();
            var storage = new LocalWabFileStorageService(config);
            var tableId = Guid.NewGuid();

            await using var badStream = new MemoryStream([1, 2, 3]);
            var rejected = await storage.SaveAsync(tableId, "10", "malware.exe", "application/octet-stream", badStream, 3, ".pdf,.png", 5);
            rejected.IsFailure.Should().BeTrue();
            rejected.Error.Code.Should().Be("wab.upload.invalid_extension");

            await using var goodStream = new MemoryStream("hello pdf"u8.ToArray());
            var saved = await storage.SaveAsync(tableId, "10", "manual.pdf", "application/pdf", goodStream, 9, ".pdf,.png", 5);
            saved.IsSuccess.Should().BeTrue();

            var readRes = await storage.OpenReadAsync(saved.Value.RelativePath);
            readRes.IsSuccess.Should().BeTrue();
            await using (readRes.Value)
            {
                using var reader = new StreamReader(readRes.Value);
                (await reader.ReadToEndAsync()).Should().Be("hello pdf");
            }

            await storage.DeleteIfExistsAsync(saved.Value.RelativePath);
            var afterDelete = await storage.OpenReadAsync(saved.Value.RelativePath);
            afterDelete.IsFailure.Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task WabTableFormDesignerUiController_UploadChildAttachments_AndDownloadAttachment_WorkCorrectly()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var tableId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        var attId = Guid.NewGuid();

        tableService.Setup(s => s.UploadChildAttachmentsAsync(
                tableId,
                sectionId,
                "42",
                "101",
                It.Is<IReadOnlyList<WabUploadFileInput>>(f => f.Count == 2),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyList<WabRecordAttachmentDto>>([
                new WabRecordAttachmentDto(attId, Guid.NewGuid(), "101", sectionId, "a.pdf", "application/pdf", 5, DateTimeOffset.UtcNow),
                new WabRecordAttachmentDto(Guid.NewGuid(), Guid.NewGuid(), "101", sectionId, "b.png", "image/png", 8, DateTimeOffset.UtcNow)
            ]));

        var downloadStream = new MemoryStream([1, 2, 3, 4, 5]);
        tableService.Setup(s => s.DownloadAttachmentAsync(attId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<(WabRecordAttachmentDto Metadata, Stream Content)>((
                new WabRecordAttachmentDto(attId, Guid.NewGuid(), "101", sectionId, "a.pdf", "application/pdf", 5, DateTimeOffset.UtcNow),
                downloadStream)));

        var controller = new WabTableFormDesignerUiController(tableService.Object);
        var f1 = new FormFile(new MemoryStream([1, 2, 3, 4, 5]), 0, 5, "files", "a.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
        var f2 = new FormFile(new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]), 0, 8, "files", "b.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };

        var uploadRes = await controller.UploadChildAttachments(tableId, sectionId, "42", "101", [f1, f2]);
        var ok = uploadRes.Should().BeOfType<OkObjectResult>().Subject;
        var list = ok.Value.Should().BeAssignableTo<IReadOnlyList<WabRecordAttachmentDto>>().Subject;
        list.Should().HaveCount(2);

        var dlRes = await controller.DownloadAttachment(attId);
        var fileRes = dlRes.Should().BeOfType<FileStreamResult>().Subject;
        fileRes.FileDownloadName.Should().Be("a.pdf");
        fileRes.ContentType.Should().Be("application/pdf");
    }

    [Fact]
    public async Task SaveChildSectionAsync_AllowsMultipleSectionsForSameChildTable_WhenFilterDiffers()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");

        var parentTable = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(parentTable, conn);
        parentTable.Columns.Add(new WabColumn(parentTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));

        var childTable = new WabTable("asset_document", "Asset Document", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(childTable, conn);
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS"));
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "public.it_asset_laptop(id) ON DELETE CASCADE"));
        childTable.Columns.Add(new WabColumn(childTable.Id, varchar.Id, 3, "document_type", "Document Type", length: 50));

        var existingManualSection = new WabChildSection(
            parentTable.Id, childTable.Id, "asset_id", "Manuals",
            supportsUpload: true, allowMultipleFiles: true,
            filterColumnName: "document_type", filterValue: "Manual");

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(parentTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(parentTable);
        repo.Setup(r => r.GetTableDetailAsync(childTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(childTable);
        repo.Setup(r => r.GetChildSectionsAsync(parentTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync([existingManualSection]);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var duplicateFilter = await sut.SaveChildSectionAsync(
            parentTable.Id,
            new SaveWabChildSectionRequest(null, childTable.Id, "asset_id", "Manuals Copy", SupportsUpload: true, FilterColumnName: "document_type", FilterValue: "Manual"));
        duplicateFilter.IsFailure.Should().BeTrue();
        duplicateFilter.Error.Code.Should().Be("wab.child_section.duplicate");

        var screenshotRes = await sut.SaveChildSectionAsync(
            parentTable.Id,
            new SaveWabChildSectionRequest(null, childTable.Id, "asset_id", "Screenshots", SupportsUpload: true, FilterColumnName: "document_type", FilterValue: "Screenshot"),
            "admin");
        screenshotRes.IsSuccess.Should().BeTrue();
        screenshotRes.Value.FilterColumnName.Should().Be("document_type");
        screenshotRes.Value.FilterValue.Should().Be("Screenshot");
        screenshotRes.Value.ChildFormFields.Should().NotContain(f => f.ColumnName == "document_type");
    }

    [Fact]
    public async Task UploadChildAttachmentsAsync_AutoTagsFilterColumnAndAttachmentMetadata()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");

        var parentTable = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        parentTable.MarkCreated("admin");
        var childTable = new WabTable("asset_document", "Asset Document", "Assets", connectionId: conn.Id);
        childTable.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(childTable, conn);
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        childTable.Columns.Add(new WabColumn(childTable.Id, bigint.Id, 2, "asset_id", "Asset", isForeignKey: true, fkReference: "public.it_asset_laptop(id)", isNullable: false, inForm: true));
        childTable.Columns.Add(new WabColumn(childTable.Id, varchar.Id, 3, "document_type", "Document Type", length: 50, isNullable: false, inForm: true));
        childTable.Columns.Add(new WabColumn(childTable.Id, varchar.Id, 4, "title", "Title", length: 100, isNullable: false, inForm: true));

        var section = new WabChildSection(
            parentTable.Id, childTable.Id, "asset_id", "Screenshots",
            supportsUpload: true, allowMultipleFiles: true,
            filterColumnName: "document_type", filterValue: "Screenshot");

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var storage = new Mock<IWabFileStorageService>();
        WabRecordAttachment? capturedAttachment = null;

        repo.Setup(r => r.GetChildSectionAsync(section.Id, It.IsAny<CancellationToken>())).ReturnsAsync(section);
        repo.Setup(r => r.GetTableDetailAsync(childTable.Id, It.IsAny<CancellationToken>())).ReturnsAsync(childTable);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddRecordAttachmentAsync(It.IsAny<WabRecordAttachment>(), It.IsAny<CancellationToken>()))
            .Callback<WabRecordAttachment, CancellationToken>((a, _) => capturedAttachment = a)
            .Returns(Task.CompletedTask);

        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "public",
                "asset_document",
                It.Is<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(v =>
                    v.Any(x => x.Column.ColumnName == "document_type" && x.RawValue == "Screenshot") &&
                    v.Any(x => x.Column.ColumnName == "asset_id" && x.RawValue == "42")),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "501" }));

        storage.Setup(s => s.SaveAsync(
                childTable.Id, "501", "front_view.png", "image/png",
                It.IsAny<Stream>(), 4, It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabStoredFileResult("stored.png", "rel/stored.png", "image/png", 4)));

        var sut = new WabTableDesignerService(repo.Object, executor.Object, fileStorage: storage.Object);

        await using var ms = new MemoryStream([1, 2, 3, 4]);
        var res = await sut.UploadChildAttachmentsAsync(
            parentTable.Id, section.Id, "42", null,
            [new WabUploadFileInput("front_view.png", "image/png", 4, ms)], "admin");

        res.IsSuccess.Should().BeTrue();
        capturedAttachment.Should().NotBeNull();
        capturedAttachment!.TableName.Should().Be("public.asset_document");
        capturedAttachment.DocumentType.Should().Be("Screenshot");
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsJsonAttachmentFlagsOnJsonb_AndClearsOnNonJsonTypes()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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
            "it_asset_laptop",
            "Laptop",
            "Assets",
            "Transactional",
            "Draft",
            "Laptop assets",
            AuditEnabled: true,
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "documents_json", "Documents", null, "JSONB", null, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsJsonAttachment: true, JsonAttachmentTypes: "manual, invoice"),
                new SaveWabColumnRequest(null, "remarks", "Remarks", null, "VARCHAR", 100, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsJsonAttachment: true, JsonAttachmentTypes: "manual")
            ]);

        var result = await sut.SaveDraftAsync(table.Id, request, "admin");
        result.IsSuccess.Should().BeTrue();
        var jsonCol = result.Value.Columns.Single(c => c.ColumnName == "documents_json");
        jsonCol.IsJsonAttachment.Should().BeTrue();
        jsonCol.JsonAttachmentTypes.Should().Be("manual, invoice");

        var textCol = result.Value.Columns.Single(c => c.ColumnName == "remarks");
        textCol.IsJsonAttachment.Should().BeFalse();
        textCol.JsonAttachmentTypes.Should().BeNull();
    }

    [Fact]
    public async Task UploadJsonColumnAttachmentsAsync_NormalizesTypeKey_AndSaveRecordReassignsPendingKey()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var jsonb = dataTypes.Single(d => d.TypeName == "JSONB");

        var table = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        table.Columns.Add(new WabColumn(table.Id, jsonb.Id, 2, "documents", "Documents", isNullable: true, inForm: true, isJsonAttachment: true, jsonAttachmentTypes: "manual, invoice"));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var storage = new Mock<IWabFileStorageService>();
        var addedAttachments = new List<WabRecordAttachment>();

        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddRecordAttachmentAsync(It.IsAny<WabRecordAttachment>(), It.IsAny<CancellationToken>()))
            .Callback<WabRecordAttachment, CancellationToken>((a, _) => addedAttachments.Add(a))
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetAttachmentsByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => addedAttachments);

        storage.Setup(s => s.SaveAsync(
                table.Id, "pending", It.IsAny<string>(), "application/pdf",
                It.IsAny<Stream>(), It.IsAny<long>(), It.IsAny<string?>(), 25, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string _, string fileName, string ct, Stream _, long len, string? _, int _, CancellationToken _) =>
                Result.Success(new WabStoredFileResult($"s_{fileName}", $"rel/{fileName}", ct, len)));

        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "77" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object, fileStorage: storage.Object);

        await using var ms1 = new MemoryStream([1, 2, 3]);
        await using var ms2 = new MemoryStream([4, 5, 6, 7]);
        var uploadRes = await sut.UploadJsonColumnAttachmentsAsync(
            table.Id,
            "documents",
            "User Manual",
            null,
            "Hardware guide",
            null,
            [
                new WabUploadFileInput("guide_1.pdf", "application/pdf", 3, ms1),
                new WabUploadFileInput("guide_2.pdf", "application/pdf", 4, ms2)
            ],
            "admin");

        uploadRes.IsSuccess.Should().BeTrue();
        uploadRes.Value.Should().HaveCount(2);
        uploadRes.Value.All(x => x.AttachmentType == "user_manual").Should().BeTrue();
        uploadRes.Value[0].Name.Should().Be("guide_1");
        uploadRes.Value[0].Description.Should().Be("Hardware guide");
        addedAttachments.Should().HaveCount(2);
        addedAttachments[0].RecordKey.Should().Be("pending");
        addedAttachments[0].DocumentType.Should().Be("user_manual");

        var groupedJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["user_manual"] = uploadRes.Value
        });

        var saveRes = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["documents"] = groupedJson }));

        saveRes.IsSuccess.Should().BeTrue();
        addedAttachments.All(a => a.RecordKey == "77").Should().BeTrue();
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsFullJsonSectionSchema_AndRejectsMalformedJson()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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

        const string schemaJson = """
        {
          "formId": "dynamic_submission_form",
          "allowCustomSections": true,
          "sections": [
            {
              "key": "invoice",
              "label": "Invoice",
              "enabled": true,
              "repeatable": true,
              "minItems": 0,
              "maxItems": 10,
              "addButtonText": "+ Add Invoice",
              "fields": [
                { "name": "invoice_number", "label": "Invoice Number", "type": "text", "required": true },
                { "name": "invoice_files", "label": "Invoice Documents", "type": "file", "multiple": true, "maxFiles": 5, "acceptedTypes": [".pdf", ".png"], "maxSizeMB": 10 }
              ]
            }
          ]
        }
        """;

        var validRequest = new SaveWabTableDraftRequest(
            "it_asset_laptop",
            "Laptop",
            "Assets",
            "Transactional",
            "Draft",
            "Laptop assets",
            AuditEnabled: true,
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "documents_json", "Documents", null, "JSONB", null, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsJsonAttachment: true, JsonAttachmentTypes: schemaJson)
            ]);

        var validResult = await sut.SaveDraftAsync(table.Id, validRequest, "admin");
        validResult.IsSuccess.Should().BeTrue();
        var jsonCol = validResult.Value.Columns.Single(c => c.ColumnName == "documents_json");
        jsonCol.IsJsonAttachment.Should().BeTrue();
        jsonCol.JsonAttachmentTypes.Should().Be(schemaJson.Trim());

        var badRequest = new SaveWabTableDraftRequest(
            "it_asset_laptop",
            "Laptop",
            "Assets",
            "Transactional",
            "Draft",
            "Laptop assets",
            AuditEnabled: true,
            [
                new SaveWabColumnRequest(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true),
                new SaveWabColumnRequest(null, "documents_json", "Documents", null, "JSONB", null, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsJsonAttachment: true, JsonAttachmentTypes: "{ bad json")
            ]);

        var badResult = await sut.SaveDraftAsync(table.Id, badRequest, "admin");
        badResult.IsFailure.Should().BeTrue();
        badResult.Error.Code.Should().Be("wab.column.invalid_json_schema");
    }

    [Fact]
    public async Task UploadJsonColumnAttachmentsAsync_EnforcesSchemaFieldRules_AndReassignsNestedIdsOnSaveAndUpdate()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var jsonb = dataTypes.Single(d => d.TypeName == "JSONB");

        const string schemaJson = """
        {
          "formId": "dynamic_submission_form",
          "allowCustomSections": true,
          "sections": [
            {
              "key": "invoice",
              "label": "Invoice",
              "enabled": true,
              "repeatable": true,
              "fields": [
                { "name": "invoice_number", "label": "Invoice Number", "type": "text", "required": true },
                { "name": "invoice_files", "label": "Invoice Documents", "type": "file", "multiple": true, "maxFiles": 2, "acceptedTypes": [".pdf", ".png"], "maxSizeMB": 10 }
              ]
            },
            {
              "key": "screenshot",
              "label": "Screenshot",
              "enabled": true,
              "repeatable": false,
              "fields": [
                { "name": "screenshot_files", "label": "Screenshot", "type": "file", "multiple": false, "maxFiles": 1, "acceptedTypes": [".png"], "maxSizeMB": 5 }
              ]
            }
          ]
        }
        """;

        var table = new WabTable("it_asset_laptop", "Laptop", "Assets", connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 1, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));
        table.Columns.Add(new WabColumn(table.Id, jsonb.Id, 2, "documents", "Documents", isNullable: true, inForm: true, isJsonAttachment: true, jsonAttachmentTypes: schemaJson));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        var storage = new Mock<IWabFileStorageService>();
        var addedAttachments = new List<WabRecordAttachment>();

        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddRecordAttachmentAsync(It.IsAny<WabRecordAttachment>(), It.IsAny<CancellationToken>()))
            .Callback<WabRecordAttachment, CancellationToken>((a, _) => addedAttachments.Add(a))
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetAttachmentsByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => addedAttachments.Where(a => ids.Contains(a.Id)).ToList());

        storage.Setup(s => s.SaveAsync(
                table.Id, "pending", It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<Stream>(), It.IsAny<long>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string _, string fileName, string ct, Stream _, long len, string? _, int _, CancellationToken _) =>
                Result.Success(new WabStoredFileResult($"s_{fileName}", $"rel/{fileName}", ct, len)));

        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "88" }));

        executor.Setup(e => e.UpdateTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.Is<WabColumnDto>(c => c.ColumnName == "id"),
                "88",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "88" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object, fileStorage: storage.Object);

        await using var ms1 = new MemoryStream([1, 2, 3]);
        await using var ms2 = new MemoryStream([4, 5, 6]);
        await using var ms3 = new MemoryStream([7, 8, 9]);

        var singleOnlyFail = await sut.UploadJsonColumnAttachmentsAsync(
            table.Id, "documents", "screenshot", null, null, null,
            [
                new WabUploadFileInput("a.png", "image/png", 3, ms1),
                new WabUploadFileInput("b.png", "image/png", 3, ms2)
            ],
            "admin",
            fieldName: "screenshot_files");
        singleOnlyFail.IsFailure.Should().BeTrue();
        singleOnlyFail.Error.Code.Should().Be("wab.upload.single_file_only");

        var maxFilesFail = await sut.UploadJsonColumnAttachmentsAsync(
            table.Id, "documents", "invoice", null, null, null,
            [
                new WabUploadFileInput("i1.pdf", "application/pdf", 3, ms1),
                new WabUploadFileInput("i2.pdf", "application/pdf", 3, ms2),
                new WabUploadFileInput("i3.pdf", "application/pdf", 3, ms3)
            ],
            "admin",
            fieldName: "invoice_files");
        maxFilesFail.IsFailure.Should().BeTrue();
        maxFilesFail.Error.Code.Should().Be("wab.upload.too_many_files");

        var invoiceUpload = await sut.UploadJsonColumnAttachmentsAsync(
            table.Id, "documents", "invoice", null, null, null,
            [
                new WabUploadFileInput("inv1.pdf", "application/pdf", 3, ms1),
                new WabUploadFileInput("inv2.png", "image/png", 3, ms2)
            ],
            "admin",
            fieldName: "invoice_files");
        invoiceUpload.IsSuccess.Should().BeTrue();
        invoiceUpload.Value.Should().HaveCount(2);
        storage.Verify(s => s.SaveAsync(
            table.Id, "pending", "inv1.pdf", "application/pdf",
            It.IsAny<Stream>(), 3, ".pdf,.png", 10, It.IsAny<CancellationToken>()), Times.Once);

        var nestedSaveJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["invoice"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["invoice_number"] = "INV-2026-001",
                    ["invoice_files"] = invoiceUpload.Value
                }
            }
        });

        var saveRes = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["documents"] = nestedSaveJson }));

        saveRes.IsSuccess.Should().BeTrue();
        addedAttachments.Should().HaveCount(2);
        addedAttachments.All(a => a.RecordKey == "88").Should().BeTrue();

        var shotUpload = await sut.UploadJsonColumnAttachmentsAsync(
            table.Id, "documents", "screenshot", null, null, null,
            [new WabUploadFileInput("shot1.png", "image/png", 3, ms3)],
            "admin",
            fieldName: "screenshot_files");
        shotUpload.IsSuccess.Should().BeTrue();
        storage.Verify(s => s.SaveAsync(
            table.Id, "pending", "shot1.png", "image/png",
            It.IsAny<Stream>(), 3, ".png", 5, It.IsAny<CancellationToken>()), Times.Once);

        var nestedUpdateJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["invoice"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["invoice_number"] = "INV-2026-001",
                    ["invoice_files"] = invoiceUpload.Value
                }
            },
            ["screenshot"] = new Dictionary<string, object>
            {
                ["screenshot_files"] = shotUpload.Value
            }
        });

        var updateRes = await sut.UpdateTableRecordAsync(
            table.Id,
            new UpdateWabTableRecordRequest("88", new Dictionary<string, string?> { ["documents"] = nestedUpdateJson }));

        updateRes.IsSuccess.Should().BeTrue();
        addedAttachments.Should().HaveCount(3);
        addedAttachments.All(a => a.RecordKey == "88").Should().BeTrue();
    }

    [Fact]
    public async Task CreateDraftTableAsync_HandlesAssetCategoryForNonLookupAndClearsForLookup()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var dataTypes = WabSeedCatalog.GetDataTypes();
        WabTable? captured = null;

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetDefaultConnectionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(conn);
        repo.Setup(r => r.TableExistsAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.AddTableAsync(It.IsAny<WabTable>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, CancellationToken>((t, _) =>
            {
                typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(t, conn);
                captured = t;
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => captured);

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var itResult = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            TableName: "it_asset_laptop",
            DisplayName: "IT Asset Laptop",
            IsLookup: false,
            AssetCategory: WabAssetCategories.ItAssets));

        itResult.IsSuccess.Should().BeTrue();
        itResult.Value.IsLookup.Should().BeFalse();
        itResult.Value.AssetCategory.Should().Be("IT Assets");

        var nonItResult = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            TableName: "office_furniture",
            DisplayName: "Office Furniture",
            IsLookup: false,
            AssetCategory: WabAssetCategories.NonItAssets));

        nonItResult.IsSuccess.Should().BeTrue();
        nonItResult.Value.AssetCategory.Should().Be("Non-IT Assets");

        var optionalResult = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            TableName: "general_assets",
            DisplayName: "General Assets",
            IsLookup: false,
            AssetCategory: null));

        optionalResult.IsSuccess.Should().BeTrue();
        optionalResult.Value.AssetCategory.Should().BeNull();

        var lookupResult = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            TableName: "asset_status_lkp",
            DisplayName: "Asset Statuses",
            IsLookup: true,
            AssetCategory: WabAssetCategories.ItAssets));

        lookupResult.IsSuccess.Should().BeTrue();
        lookupResult.Value.IsLookup.Should().BeTrue();
        lookupResult.Value.AssetCategory.Should().BeNull();

        var invalidResult = await sut.CreateDraftTableAsync(new CreateWabTableRequest(
            TableName: "bad_asset_cat",
            DisplayName: "Bad Asset Category",
            IsLookup: false,
            AssetCategory: "Vehicles"));

        invalidResult.IsFailure.Should().BeTrue();
        invalidResult.Error.Code.Should().Be("wab.table.invalid_asset_category");
    }

    [Fact]
    public async Task SaveDraftAsync_UpdatesAssetCategory_AndClearsWhenLookupEnabled()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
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

        var cols = new List<SaveWabColumnRequest>
        {
            new(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true)
        };

        var toNonIt = await sut.SaveDraftAsync(table.Id, new SaveWabTableDraftRequest(
            "it_asset_laptop", "IT Asset Laptop", "General", "Transactional", "Draft", null, true, cols,
            IsLookup: false, AssetCategory: WabAssetCategories.NonItAssets), "admin");

        toNonIt.IsSuccess.Should().BeTrue();
        toNonIt.Value.AssetCategory.Should().Be("Non-IT Assets");

        var toNone = await sut.SaveDraftAsync(table.Id, new SaveWabTableDraftRequest(
            "it_asset_laptop", "IT Asset Laptop", "General", "Transactional", "Draft", null, true, cols,
            IsLookup: false, AssetCategory: null), "admin");

        toNone.IsSuccess.Should().BeTrue();
        toNone.Value.AssetCategory.Should().BeNull();

        var toLookup = await sut.SaveDraftAsync(table.Id, new SaveWabTableDraftRequest(
            "it_asset_laptop", "IT Asset Laptop", "General", "Transactional", "Draft", null, true, cols,
            IsLookup: true, AssetCategory: WabAssetCategories.ItAssets), "admin");

        toLookup.IsSuccess.Should().BeTrue();
        toLookup.Value.IsLookup.Should().BeTrue();
        toLookup.Value.AssetCategory.Should().BeNull();
    }

    [Fact]
    public async Task WabTableFormDesignerUiController_Index_PopulatesForeignKeyDisplayMapsForGridRows()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var createdId = Guid.NewGuid();

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(createdId, "public", "pg_core_dev", "it_asset_laptop", "IT Asset Laptop", "Assets", "Transactional", "Created", "v1.0", 3, DateTimeOffset.UtcNow)
            ]);

        var detail = new WabTableDetailDto(
            createdId, "public", Guid.NewGuid(), "pg_core_dev",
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
        tableService.Setup(s => s.GetReferenceSampleRowsAsync("public", "asset_building", "id", createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WabReferenceSampleRowDto("10", "Main Wing (10)")]);
        tableService.Setup(s => s.GetTableRecordsAsync(createdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(
                ["id", "location_id", "building_id"],
                [new Dictionary<string, string?> { ["id"] = "100", ["location_id"] = "1", ["building_id"] = "10" }])));

        var controller = new WabTableFormDesignerUiController(tableService.Object);

        var viewResult = (await controller.Index()).Should().BeOfType<ViewResult>().Subject;
        var model = viewResult.Model.Should().BeOfType<WabTableFormDesignerViewModel>().Subject;

        model.ForeignKeyLookups.Should().ContainKey("location_id");
        model.ForeignKeyLookups.Should().NotContainKey("building_id");
        model.ForeignKeyDisplayMaps.Should().NotBeNull();
        model.ForeignKeyDisplayMaps!["location_id"]["1"].Should().Be("HQ");
        model.ForeignKeyDisplayMaps["building_id"]["10"].Should().Be("Main Wing");
    }

    [Fact]
    public async Task SaveDraftAsync_PersistsIsRequired_AndSaveAndUpdateRecordEnforceIt()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();

        repo.Setup(r => r.GetTableForUpdateAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.TableExistsAsync("it_asset_laptop", table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        repo.Setup(r => r.ReplaceColumnsAsync(table, It.IsAny<IReadOnlyList<WabColumn>>(), It.IsAny<CancellationToken>()))
            .Callback<WabTable, IReadOnlyList<WabColumn>, CancellationToken>((t, cols, _) =>
            {
                t.Columns.Clear();
                foreach (var c in cols) t.Columns.Add(c);
            })
            .Returns(Task.CompletedTask);
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);

        executor.Setup(e => e.InsertTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "1", ["name"] = "ThinkPad" }));

        executor.Setup(e => e.UpdateTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.Is<WabColumnDto>(c => c.ColumnName == "id"),
                "1",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "1", ["name"] = "ThinkPad X1" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var cols = new List<SaveWabColumnRequest>
        {
            new(null, "id", "ID", null, "BIGINT", null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true, IsRequired: true),
            new(null, "name", "Asset Name", null, "VARCHAR", 100, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsRequired: true),
            new(null, "notes", "Notes", null, "VARCHAR", 200, null, null, false, false, null, true, false, null, "NONE", true, true, true, IsRequired: false)
        };

        var draftRes = await sut.SaveDraftAsync(table.Id, new SaveWabTableDraftRequest(
            "it_asset_laptop", "IT Asset Laptop", "General", "Transactional", "Draft", null, true, cols,
            AssetCategory: WabAssetCategories.ItAssets), "admin");

        draftRes.IsSuccess.Should().BeTrue();
        draftRes.Value.Columns.Single(c => c.ColumnName == "id").IsRequired.Should().BeFalse();
        var nameCol = draftRes.Value.Columns.Single(c => c.ColumnName == "name");
        nameCol.IsNullable.Should().BeTrue();
        nameCol.IsRequired.Should().BeTrue();
        draftRes.Value.Columns.Single(c => c.ColumnName == "notes").IsRequired.Should().BeFalse();

        table.MarkCreated("admin");

        var missingCreate = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["notes"] = "Optional" }));
        missingCreate.IsFailure.Should().BeTrue();
        missingCreate.Error.Code.Should().Be("wab.record.required_field");

        var validCreate = await sut.SaveTableRecordAsync(
            table.Id,
            new SaveWabTableRecordRequest(new Dictionary<string, string?> { ["name"] = "ThinkPad", ["notes"] = "" }));
        validCreate.IsSuccess.Should().BeTrue();

        var missingUpdate = await sut.UpdateTableRecordAsync(
            table.Id,
            new UpdateWabTableRecordRequest("1", new Dictionary<string, string?> { ["name"] = "   ", ["notes"] = "Updated" }));
        missingUpdate.IsFailure.Should().BeTrue();
        missingUpdate.Error.Code.Should().Be("wab.record.required_field");

        var validUpdate = await sut.UpdateTableRecordAsync(
            table.Id,
            new UpdateWabTableRecordRequest("1", new Dictionary<string, string?> { ["name"] = "ThinkPad X1" }));
        validUpdate.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task GetParentRecordDetailAsync_AndUpdateTableRecordAsync_PreferSingleIdentityPkWhenAdditionalPkExists()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");
        var table = new WabTable("it_asset_laptop", "IT Asset Laptop", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        table.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(table, conn);

        var dataTypes = WabSeedCatalog.GetDataTypes();
        var bigint = dataTypes.Single(d => d.TypeName == "BIGINT");
        var varchar = dataTypes.Single(d => d.TypeName == "VARCHAR");
        table.Columns.Add(new WabColumn(table.Id, varchar.Id, 1, "name", "Name", isPrimaryKey: true, isNullable: false, identityMode: "NONE", inForm: true));
        table.Columns.Add(new WabColumn(table.Id, bigint.Id, 2, "id", "ID", isPrimaryKey: true, isNullable: false, identityMode: "ALWAYS", inForm: false));

        var repo = new Mock<IWabTableDesignerRepository>();
        var executor = new Mock<IPhysicalSchemaExecutor>();
        repo.Setup(r => r.GetTableDetailAsync(table.Id, It.IsAny<CancellationToken>())).ReturnsAsync(table);
        repo.Setup(r => r.GetDataTypesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dataTypes);
        executor.Setup(e => e.GetFilteredTableRecordsAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.IsAny<IReadOnlyList<string>>(),
                It.Is<WabColumnDto>(c => c.ColumnName == "id"),
                "42",
                "id",
                1,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(
                ["name", "id"],
                [new Dictionary<string, string?> { ["id"] = "42", ["name"] = "MacBook" }])));

        executor.Setup(e => e.UpdateTableRecordAsync(
                conn,
                "public",
                "it_asset_laptop",
                It.Is<WabColumnDto>(c => c.ColumnName == "id"),
                "42",
                It.IsAny<IReadOnlyList<(WabColumnDto Column, string? RawValue)>>(),
                It.IsAny<IReadOnlyList<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyDictionary<string, string?>>(new Dictionary<string, string?> { ["id"] = "42", ["name"] = "MacBook Pro" }));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var detailRes = await sut.GetParentRecordDetailAsync(table.Id, "42");
        detailRes.IsSuccess.Should().BeTrue();
        detailRes.Value.KeyValue.Should().Be("42");

        var updateRes = await sut.UpdateTableRecordAsync(
            table.Id,
            new UpdateWabTableRecordRequest("42", new Dictionary<string, string?> { ["name"] = "MacBook Pro" }));
        updateRes.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task GetDashboardAssetSummaryAsync_AggregatesCreatedItAndNonItAssetRecordCounts()
    {
        var conn = new WabDatabaseConnection("pg_core_dev", "localhost", 5432, "iats", "postgres", "ConnectionStrings:Default");

        var itLaptops = new WabTable("it_laptops", "Laptops", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        itLaptops.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(itLaptops, conn);

        var itMonitors = new WabTable("it_monitors", "Monitors", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        itMonitors.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(itMonitors, conn);

        var nonItDesks = new WabTable("non_it_desks", "Desks", "General", assetCategory: WabAssetCategories.NonItAssets, connectionId: conn.Id);
        nonItDesks.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(nonItDesks, conn);

        var nonItBroken = new WabTable("non_it_missing", "Missing Table", "General", assetCategory: WabAssetCategories.NonItAssets, connectionId: conn.Id);
        nonItBroken.MarkCreated("admin");
        typeof(WabTable).GetProperty(nameof(WabTable.Connection))!.SetValue(nonItBroken, conn);

        var draftIt = new WabTable("it_draft", "Draft IT", "General", assetCategory: WabAssetCategories.ItAssets, connectionId: conn.Id);
        var lookupTbl = new WabTable("lkp_status", "Status Lookup", "General", isLookup: true, connectionId: conn.Id);
        lookupTbl.MarkCreated("admin");
        var uncategorizedTbl = new WabTable("other_tbl", "Other", "General", assetCategory: null, connectionId: conn.Id);
        uncategorizedTbl.MarkCreated("admin");

        var repo = new Mock<IWabTableDesignerRepository>();
        repo.Setup(r => r.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([itLaptops, itMonitors, nonItDesks, nonItBroken, draftIt, lookupTbl, uncategorizedTbl]);

        var executor = new Mock<IPhysicalSchemaExecutor>();
        executor.Setup(e => e.GetTableRecordCountAsync(conn, "public", "it_laptops", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(12L));
        executor.Setup(e => e.GetTableRecordCountAsync(conn, "public", "it_monitors", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(8L));
        executor.Setup(e => e.GetTableRecordCountAsync(conn, "public", "non_it_desks", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(5L));
        executor.Setup(e => e.GetTableRecordCountAsync(conn, "public", "non_it_missing", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<long>(new Error("wab.record.count_failed", "relation does not exist")));

        var sut = new WabTableDesignerService(repo.Object, executor.Object);

        var summary = await sut.GetDashboardAssetSummaryAsync();

        summary.ItAssetsItemCount.Should().Be(20L);
        summary.ItAssetsTableCount.Should().Be(2);
        summary.NonItAssetsItemCount.Should().Be(5L);
        summary.NonItAssetsTableCount.Should().Be(2);
        summary.FailedTableCount.Should().Be(1);
        summary.ItAssetTables.Select(t => t.DisplayName).Should().ContainInOrder("Laptops", "Monitors");
        summary.NonItAssetTables.Select(t => t.DisplayName).Should().ContainInOrder("Desks", "Missing Table");

        executor.Verify(e => e.GetTableRecordCountAsync(It.IsAny<WabDatabaseConnection?>(), "public", "it_draft", It.IsAny<CancellationToken>()), Times.Never);
        executor.Verify(e => e.GetTableRecordCountAsync(It.IsAny<WabDatabaseConnection?>(), "public", "lkp_status", It.IsAny<CancellationToken>()), Times.Never);
        executor.Verify(e => e.GetTableRecordCountAsync(It.IsAny<WabDatabaseConnection?>(), "public", "other_tbl", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NpgsqlPhysicalSchemaExecutor_GetTableRecordCountAsync_RejectsInvalidIdentifiers()
    {
        var config = new ConfigurationBuilder().Build();
        var executor = new NpgsqlPhysicalSchemaExecutor(config);

        var badSchema = await executor.GetTableRecordCountAsync(null, "INVALID-SCHEMA", "it_laptops");
        badSchema.IsFailure.Should().BeTrue();
        badSchema.Error.Code.Should().Be("wab.schema.invalid_name");

        var badTable = await executor.GetTableRecordCountAsync(null, "public", "InvalidTable");
        badTable.IsFailure.Should().BeTrue();
        badTable.Error.Code.Should().Be("wab.table.invalid_name");
    }

    [Fact]
    public async Task WabTableFormDesignerUiController_EnforcesPerTableSubModulePermissionsWhenConfigured()
    {
        var tableService = new Mock<IWabTableDesignerService>();
        var setupState = new Mock<Iats.Infrastructure.Common.Authorization.IPermissionSetupState>();
        setupState.Setup(s => s.HasAnyConfiguredPermissionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var laptopsId = Guid.NewGuid();
        var monitorsId = Guid.NewGuid();

        tableService.Setup(s => s.GetTablesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabTableSummaryDto(laptopsId, "public", "pg_core_dev", "it_laptops", "Laptops", "General", "Transactional", "Created", "v1.0", 1, DateTimeOffset.UtcNow, IsLookup: false, AssetCategory: WabAssetCategories.ItAssets),
                new WabTableSummaryDto(monitorsId, "public", "pg_core_dev", "it_monitors", "Monitors", "General", "Transactional", "Created", "v1.0", 1, DateTimeOffset.UtcNow, IsLookup: false, AssetCategory: WabAssetCategories.ItAssets)
            ]);

        var laptopDetail = new WabTableDetailDto(
            laptopsId, "public", Guid.NewGuid(), "pg_core_dev",
            "it_laptops", "Laptops", "General", "Transactional", null, true, "Created", "v1.0", true, DateTimeOffset.UtcNow,
            [new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "BIGINT", 1, "id", "ID", null, null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true)],
            new WabValidationResultDto(true, [], [], ""),
            IsLookup: false,
            AssetCategory: WabAssetCategories.ItAssets);

        var monitorDetail = new WabTableDetailDto(
            monitorsId, "public", Guid.NewGuid(), "pg_core_dev",
            "it_monitors", "Monitors", "General", "Transactional", null, true, "Created", "v1.0", true, DateTimeOffset.UtcNow,
            [new WabColumnDto(Guid.NewGuid(), Guid.NewGuid(), "BIGINT", 1, "id", "ID", null, null, null, null, true, false, null, false, true, null, "ALWAYS", true, false, true)],
            new WabValidationResultDto(true, [], [], ""),
            IsLookup: false,
            AssetCategory: WabAssetCategories.ItAssets);

        tableService.Setup(s => s.GetTableDetailAsync(laptopsId, It.IsAny<CancellationToken>())).ReturnsAsync(laptopDetail);
        tableService.Setup(s => s.GetTableDetailAsync(monitorsId, It.IsAny<CancellationToken>())).ReturnsAsync(monitorDetail);
        tableService.Setup(s => s.GetTableRecordsAsync(laptopsId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WabTableRecordsDto(["id"], [])));
        tableService.Setup(s => s.SaveTableRecordAsync(laptopsId, It.IsAny<SaveWabTableRecordRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new SaveWabTableRecordResultDto("Saved", new Dictionary<string, string?>())));

        var identity = new System.Security.Claims.ClaimsIdentity(
            [
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "user1"),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Operator"),
                new System.Security.Claims.Claim("permission", Iats.Infrastructure.Common.Authorization.PermissionClaims.SubModule("IT_ASSETS", "IT_LAPTOPS", "view")),
                new System.Security.Claims.Claim("permission", Iats.Infrastructure.Common.Authorization.PermissionClaims.SubModule("IT_ASSETS", "IT_LAPTOPS", "add"))
            ],
            "TestAuth");

        var controller = new WabTableFormDesignerUiController(tableService.Object, setupState.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(identity)
                }
            },
            TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(new DefaultHttpContext(), Mock.Of<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider>())
        };

        var indexRes = await controller.Index();
        var view = indexRes.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<WabTableFormDesignerViewModel>().Subject;
        model.GeneratedTables.Should().ContainSingle(t => t.Id == laptopsId);
        model.CanAdd.Should().BeTrue();
        model.CanEdit.Should().BeFalse();
        model.CanDelete.Should().BeFalse();

        var forbiddenRes = await controller.Index(tableId: monitorsId);
        forbiddenRes.Should().BeOfType<ForbidResult>();

        var insertForm = new FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>());
        var addRes = await controller.SaveRecord(laptopsId, insertForm);
        addRes.Should().BeOfType<RedirectToActionResult>();

        var updateForm = new FormCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["__RecordKey"] = "1"
        });
        var editRes = await controller.SaveRecord(laptopsId, updateForm);
        editRes.Should().BeOfType<ForbidResult>();
    }
}
