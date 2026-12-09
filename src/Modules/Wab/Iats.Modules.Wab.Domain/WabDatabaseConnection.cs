using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents a configured PostgreSQL database connection per environment
/// persisted in <c>wab_meta.wab_database_connection</c>.
/// </summary>
public sealed class WabDatabaseConnection : AuditableEntity
{
    public Guid EnvironmentId { get; private set; }
    public string ConnectionName { get; private set; } = string.Empty;
    public string Host { get; private set; } = string.Empty;
    public int Port { get; private set; } = 5432;
    public string DatabaseName { get; private set; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public string? PasswordSecretRef { get; private set; }
    public string SslMode { get; private set; } = "Verify-Full";
    public string? PgVersion { get; private set; }
    public int? LastLatencyMs { get; private set; }
    public DateTimeOffset? LastTestedAt { get; private set; }
    public bool? LastTestSucceeded { get; private set; }
    public string? LastTestMessage { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public WabEnvironment Environment { get; private set; } = null!;
    public ICollection<WabSchema> Schemas { get; private set; } = [];

    private WabDatabaseConnection() { }

    public WabDatabaseConnection(
        Guid environmentId,
        string connectionName,
        string host,
        int port,
        string databaseName,
        string username,
        string? passwordSecretRef,
        string sslMode = "Verify-Full",
        bool isActive = true,
        string? createdBy = null)
    {
        if (environmentId == Guid.Empty)
            throw new ArgumentException("EnvironmentId cannot be empty.", nameof(environmentId));

        EnvironmentId = environmentId;
        Update(connectionName, host, port, databaseName, username, passwordSecretRef, sslMode, isActive, createdBy);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void Update(
        string connectionName,
        string host,
        int port,
        string databaseName,
        string username,
        string? passwordSecretRef,
        string sslMode,
        bool isActive,
        string? updatedBy = null)
    {
        if (string.IsNullOrWhiteSpace(connectionName))
            throw new ArgumentException("Connection name cannot be empty.", nameof(connectionName));
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host cannot be empty.", nameof(host));
        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "Port must be between 1 and 65535.");
        if (string.IsNullOrWhiteSpace(databaseName))
            throw new ArgumentException("Database name cannot be empty.", nameof(databaseName));
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Username cannot be empty.", nameof(username));
        if (string.IsNullOrWhiteSpace(sslMode))
            throw new ArgumentException("SSL mode cannot be empty.", nameof(sslMode));

        ConnectionName = connectionName.Trim();
        Host = host.Trim();
        Port = port;
        DatabaseName = databaseName.Trim();
        Username = username.Trim();
        PasswordSecretRef = string.IsNullOrWhiteSpace(passwordSecretRef) ? null : passwordSecretRef.Trim();
        SslMode = sslMode.Trim();
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void RecordTestResult(bool succeeded, string? pgVersion, int? latencyMs, string? message)
    {
        LastTestSucceeded = succeeded;
        PgVersion = string.IsNullOrWhiteSpace(pgVersion) ? PgVersion : pgVersion.Trim();
        LastLatencyMs = latencyMs;
        LastTestMessage = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        LastTestedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
