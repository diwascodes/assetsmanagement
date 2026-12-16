using Iats.Modules.Wab.Domain;

namespace Iats.Modules.Wab.Application;

public sealed class WabSchemaService(
    IWabSchemaRepository repository,
    IWabDefaultConnectionProvider defaultConnectionProvider) : IWabSchemaService
{
    public async Task<IReadOnlyList<WabConnectionOptionDto>> GetConnectionsAsync(CancellationToken cancellationToken = default)
    {
        var connections = await repository.GetConnectionsAsync(activeOnly: true, cancellationToken);
        if (connections.Count == 0)
        {
            var defaultConn = await TrySeedDefaultConnectionAsync(cancellationToken);
            if (defaultConn is not null)
                connections = await repository.GetConnectionsAsync(activeOnly: true, cancellationToken);
        }

        return connections
            .Select(c => new WabConnectionOptionDto(
                c.Id,
                c.ConnectionName,
                c.Host,
                c.Port,
                c.DatabaseName,
                c.IsActive))
            .ToList();
    }

    private async Task<WabDatabaseConnection?> TrySeedDefaultConnectionAsync(CancellationToken cancellationToken)
    {
        var metadata = defaultConnectionProvider.GetDefaultDevConnectionMetadata();
        if (metadata is null)
            return null;

        var connection = new WabDatabaseConnection(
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
}
