using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public sealed class WabSchemaService(
    IWabSchemaRepository repository,
    IPhysicalSchemaExecutor physicalSchemaExecutor,
    IWabDefaultConnectionProvider defaultConnectionProvider) : IWabSchemaService
{
    public async Task<IReadOnlyList<WabConnectionOptionDto>> GetConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var connections = await repository.GetConnectionsAsync(activeOnly: true, cancellationToken);
        if (connections.Count == 0)
        {
            var defaultConn = await TrySeedDefaultDevConnectionAsync(cancellationToken);
            if (defaultConn is not null)
                connections = await repository.GetConnectionsAsync(activeOnly: true, cancellationToken);
        }

        return connections
            .Select(c => new WabConnectionOptionDto(
                c.Id,
                c.ConnectionName,
                c.Environment?.Code ?? "DEV",
                c.Host,
                c.Port,
                c.DatabaseName,
                c.IsActive))
            .ToList();
    }

    public async Task<IReadOnlyList<WabSchemaItemDto>> GetSchemasAsync(CancellationToken cancellationToken = default)
    {
        var entries = await repository.GetSchemasAsync(cancellationToken);
        return entries
            .Select(e => MapToDto(e.Schema, e.ConnectionName, e.EnvironmentCode, e.TableCount))
            .ToList();
    }

    public async Task<Result<CreateWabSchemaResultDto>> CreateSchemaAsync(
        CreateWabSchemaRequest request,
        string? createdBy = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(request.SchemaName, out var nameError))
            return Result.Failure<CreateWabSchemaResultDto>(Error.Validation("wab.schema.invalid_name", nameError!));

        if (string.IsNullOrWhiteSpace(request.DisplayName))
            return Result.Failure<CreateWabSchemaResultDto>(Error.Validation("wab.schema.display_name_required", "Display name is required."));

        if (string.IsNullOrWhiteSpace(request.ApplicationModule))
            return Result.Failure<CreateWabSchemaResultDto>(Error.Validation("wab.schema.app_module_required", "Application module is required."));

        var normalizedSchemaName = request.SchemaName.Trim();

        WabDatabaseConnection? connection = null;
        if (request.ConnectionId.HasValue && request.ConnectionId.Value != Guid.Empty)
        {
            connection = await repository.GetConnectionByIdAsync(request.ConnectionId.Value, cancellationToken);
            if (connection is null)
            {
                return Result.Failure<CreateWabSchemaResultDto>(
                    Error.NotFound("wab.connection.not_found", "Selected database connection was not found."));
            }
        }
        else
        {
            var existing = await repository.GetConnectionsAsync(activeOnly: true, cancellationToken);
            connection = existing.FirstOrDefault() ?? await TrySeedDefaultDevConnectionAsync(cancellationToken);
            if (connection is null)
            {
                return Result.Failure<CreateWabSchemaResultDto>(
                    Error.Validation("wab.connection.required", "No database connection is configured. Configure a connection first."));
            }
        }

        if (await repository.SchemaExistsAsync(connection.Id, normalizedSchemaName, cancellationToken))
        {
            return Result.Failure<CreateWabSchemaResultDto>(
                Error.Conflict("wab.schema.duplicate", $"Schema '{normalizedSchemaName}' already exists on connection '{connection.ConnectionName}'."));
        }

        var physicalCreated = false;
        if (request.CreatePhysicalSchema)
        {
            var ddlResult = await physicalSchemaExecutor.CreateSchemaIfNotExistsAsync(connection, normalizedSchemaName, cancellationToken);
            if (ddlResult.IsFailure)
                return Result.Failure<CreateWabSchemaResultDto>(ddlResult.Error);

            physicalCreated = true;
        }

        var schema = new WabSchema(
            connection.Id,
            normalizedSchemaName,
            request.DisplayName.Trim(),
            request.ApplicationModule.Trim(),
            request.Description,
            status: "Active",
            isSystem: false,
            isActive: true,
            createdBy: createdBy);

        await repository.AddSchemaAsync(schema, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var envCode = connection.Environment?.Code ?? "DEV";
        var dto = MapToDto(schema, connection.ConnectionName, envCode, tableCount: 0);
        var message = physicalCreated
            ? $"Created PostgreSQL schema '{schema.SchemaName}' and registered it in wab_meta.wab_schema_master."
            : $"Registered schema metadata '{schema.SchemaName}' in wab_meta.wab_schema_master.";

        return Result.Success(new CreateWabSchemaResultDto(dto, physicalCreated, message));
    }

    public async Task<Result<WabSchemaItemDto>> EnsurePublicSchemaAsync(
        string? createdBy = null,
        CancellationToken cancellationToken = default)
    {
        var schemas = await GetSchemasAsync(cancellationToken);
        var existingPublic = schemas.FirstOrDefault(s =>
            string.Equals(s.SchemaName, "public", StringComparison.OrdinalIgnoreCase));
        if (existingPublic is not null)
            return Result.Success(existingPublic);

        var createResult = await CreateSchemaAsync(
            new CreateWabSchemaRequest(
                ConnectionId: null,
                SchemaName: "public",
                DisplayName: "Public",
                ApplicationModule: "General",
                Description: "Default PostgreSQL public schema",
                CreatePhysicalSchema: false),
            createdBy,
            cancellationToken);

        if (createResult.IsSuccess)
            return Result.Success(createResult.Value.Schema);

        if (createResult.Error.Type == ErrorType.Conflict)
        {
            schemas = await GetSchemasAsync(cancellationToken);
            existingPublic = schemas.FirstOrDefault(s =>
                string.Equals(s.SchemaName, "public", StringComparison.OrdinalIgnoreCase));
            if (existingPublic is not null)
                return Result.Success(existingPublic);
        }

        return Result.Failure<WabSchemaItemDto>(createResult.Error);
    }

    private async Task<WabDatabaseConnection?> TrySeedDefaultDevConnectionAsync(CancellationToken cancellationToken)
    {
        var metadata = defaultConnectionProvider.GetDefaultDevConnectionMetadata();
        if (metadata is null)
            return null;

        var devEnv = await repository.GetEnvironmentByCodeAsync("DEV", cancellationToken);
        if (devEnv is null)
            return null;

        var connection = new WabDatabaseConnection(
            devEnv.Id,
            metadata.ConnectionName,
            metadata.Host,
            metadata.Port,
            metadata.DatabaseName,
            metadata.Username,
            metadata.PasswordSecretRef,
            sslMode: "Prefer",
            isActive: true,
            createdBy: "system");

        await repository.AddConnectionAsync(connection, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return await repository.GetConnectionByIdAsync(connection.Id, cancellationToken) ?? connection;
    }

    private static WabSchemaItemDto MapToDto(WabSchema schema, string connectionName, string environmentCode, int tableCount) =>
        new(
            schema.Id,
            schema.ConnectionId,
            connectionName,
            environmentCode,
            schema.SchemaName,
            schema.DisplayName,
            schema.ApplicationModule,
            schema.Description,
            schema.Status,
            schema.IsSystem,
            schema.IsActive,
            tableCount,
            schema.CreatedAt);
}
