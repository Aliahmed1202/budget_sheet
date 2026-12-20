using HammerBudget.Application.Auth;

namespace HammerBudget.Application.Ingestion;

public interface IIngestionPipeline
{
    Task<AuthResult<IngestionDryRunResult>> DryRunAsync(IngestionDryRunRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<IngestionCommitResult>> CommitAsync(Guid batchId, IngestionCommitRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> RollbackAsync(Guid batchId, CancellationToken cancellationToken = default);
    Task<AuthResult<IReadOnlyList<IngestionBatchDto>>> GetBatchesAsync(string? countryCode, int? fiscalYear, CancellationToken cancellationToken = default);
}

public interface IExcelTemplateService
{
    byte[] GenerateTemplateXlsx(string datasetName);
    (IReadOnlyList<Dictionary<string, string?>> Rows, string FileHashSha256) ParseFile(
        Stream fileStream,
        string fileName,
        long fileSizeBytes);
}

public interface IQuickBooksClient
{
    Task<IReadOnlyList<Dictionary<string, string?>>> PullActualsAsync(string countryCode, int fiscalYear, int monthIndex, CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(string countryCode, CancellationToken cancellationToken = default);
}

public interface IErpClient
{
    Task<IReadOnlyList<Dictionary<string, string?>>> PullActualsAsync(string countryCode, int fiscalYear, int monthIndex, CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(string countryCode, CancellationToken cancellationToken = default);
}

public interface IDataConnector
{
    string ConnectorKey { get; }
    Task<IReadOnlyList<Dictionary<string, string?>>> PullDatasetAsync(string countryCode, int fiscalYear, string datasetName, string? baseUrl, CancellationToken cancellationToken = default);
}

public interface IConnectorService
{
    Task<AuthResult<IReadOnlyList<ConnectorDto>>> GetConnectorsAsync(string? countryCode, CancellationToken cancellationToken = default);
    Task<AuthResult<bool>> TestConnectionAsync(Guid connectorId, CancellationToken cancellationToken = default);
    Task<AuthResult<SyncRunDto>> SyncNowAsync(Guid connectorId, string datasetName, int fiscalYear, CancellationToken cancellationToken = default);
    Task<AuthResult<IReadOnlyList<SyncRunDto>>> GetSyncRunsAsync(Guid? connectorId, CancellationToken cancellationToken = default);
    bool VerifyWebhookSignature(string payload, string signatureHeader, string timestampHeader, string secret);
}
