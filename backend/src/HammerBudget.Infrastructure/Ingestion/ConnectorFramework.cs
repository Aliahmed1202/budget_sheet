using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Ingestion;

public sealed class SimulatedQuickBooksClient : IQuickBooksClient
{
    public Task<IReadOnlyList<Dictionary<string, string?>>> PullActualsAsync(
        string countryCode, int fiscalYear, int monthIndex, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Dictionary<string, string?>> rows =
        [
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["MonthIndex"] = monthIndex.ToString(),
                ["ProjectCode"] = $"{countryCode}-SIM-1",
                ["QbAccountCode"] = "2030",
                ["MetricCategory"] = "COGS_RESOURCES",
                ["AmountLocal"] = "1250000",
                ["SourceSystem"] = "QUICKBOOKS",
                ["ExternalReference"] = $"QB-{countryCode}-{fiscalYear}-{monthIndex}-1"
            }
        ];
        return Task.FromResult(rows);
    }

    public Task<bool> TestConnectionAsync(string countryCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

public sealed class SimulatedErpClient : IErpClient
{
    public Task<IReadOnlyList<Dictionary<string, string?>>> PullActualsAsync(
        string countryCode, int fiscalYear, int monthIndex, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Dictionary<string, string?>> rows =
        [
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["MonthIndex"] = monthIndex.ToString(),
                ["ProjectCode"] = $"{countryCode}-SIM-1",
                ["QbAccountCode"] = "2034",
                ["MetricCategory"] = "COGS_SUBCO",
                ["AmountLocal"] = "850000",
                ["SourceSystem"] = "ERP",
                ["ExternalReference"] = $"ERP-{countryCode}-{fiscalYear}-{monthIndex}-1"
            }
        ];
        return Task.FromResult(rows);
    }

    public Task<bool> TestConnectionAsync(string countryCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

public sealed class GenericRestCsvConnector : IDataConnector
{
    public string ConnectorKey => "REST_CSV";

    public static bool IsSafeExternalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (IPAddress.TryParse(uri.Host, out IPAddress? ip))
        {
            return !IsPrivateOrLoopback(ip);
        }

        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool IsPrivateOrLoopback(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }
        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
    }

    public Task<IReadOnlyList<Dictionary<string, string?>>> PullDatasetAsync(
        string countryCode, int fiscalYear, string datasetName, string? baseUrl, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(baseUrl) && !IsSafeExternalUrl(baseUrl))
        {
            throw new InvalidOperationException("SSRF protection: connector URL must be a public HTTPS host.");
        }

        return Task.FromResult<IReadOnlyList<Dictionary<string, string?>>>([]);
    }
}

public sealed class ConnectorService : IConnectorService
{
    private readonly IAppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IQuickBooksClient _qbClient;
    private readonly IErpClient _erpClient;
    private readonly IIngestionPipeline _pipeline;
    private readonly IAuditService _audit;

    public ConnectorService(
        IAppDbContext dbContext,
        ICurrentUserService currentUser,
        IQuickBooksClient qbClient,
        IErpClient erpClient,
        IIngestionPipeline pipeline,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _qbClient = qbClient;
        _erpClient = erpClient;
        _pipeline = pipeline;
        _audit = audit;
    }

    public async Task<AuthResult<IReadOnlyList<ConnectorDto>>> GetConnectorsAsync(
        string? countryCode,
        CancellationToken cancellationToken = default)
    {
        IQueryable<IntegrationConnector> q = _dbContext.IntegrationConnectors.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            string cc = countryCode.Trim().ToUpperInvariant();
            q = q.Where(c => c.CountryCode == cc);
        }

        var items = await q
            .OrderBy(c => c.CountryCode)
            .ThenBy(c => c.ConnectorType)
            .Select(c => new ConnectorDto(
                c.Id,
                c.CountryCode,
                c.ConnectorType,
                c.Name,
                c.IsEnabled,
                c.BaseUrl,
                c.CronSchedule,
                c.HealthStatus,
                c.LastSyncAtUtc))
            .ToListAsync(cancellationToken);

        return AuthResult<IReadOnlyList<ConnectorDto>>.Ok(items);
    }

    public async Task<AuthResult<bool>> TestConnectionAsync(Guid connectorId, CancellationToken cancellationToken = default)
    {
        IntegrationConnector? connector = await _dbContext.IntegrationConnectors
            .FirstOrDefaultAsync(c => c.Id == connectorId, cancellationToken);
        if (connector is null)
        {
            return AuthResult<bool>.Fail(404, "Connector not found.");
        }

        if (!string.IsNullOrWhiteSpace(connector.BaseUrl) && !GenericRestCsvConnector.IsSafeExternalUrl(connector.BaseUrl))
        {
            connector.HealthStatus = ConnectorHealthStatus.OFFLINE;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return AuthResult<bool>.Fail(422, "Connector BaseUrl blocked by SSRF policy.");
        }

        bool healthy = connector.ConnectorType switch
        {
            ConnectorType.QUICKBOOKS => await _qbClient.TestConnectionAsync(connector.CountryCode, cancellationToken),
            ConnectorType.ERP => await _erpClient.TestConnectionAsync(connector.CountryCode, cancellationToken),
            _ => true
        };

        connector.HealthStatus = healthy ? ConnectorHealthStatus.HEALTHY : ConnectorHealthStatus.OFFLINE;
        connector.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "IntegrationConnector",
            connector.Id.ToString(),
            "CONNECTOR_TESTED",
            $"Tested {connector.ConnectorType} connector for {connector.CountryCode}: {connector.HealthStatus}.",
            connector.CountryCode), cancellationToken);

        return AuthResult<bool>.Ok(healthy);
    }

    public async Task<AuthResult<SyncRunDto>> SyncNowAsync(
        Guid connectorId,
        string datasetName,
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        IntegrationConnector? connector = await _dbContext.IntegrationConnectors
            .FirstOrDefaultAsync(c => c.Id == connectorId, cancellationToken);
        if (connector is null)
        {
            return AuthResult<SyncRunDto>.Fail(404, "Connector not found.");
        }

        DateTimeOffset started = DateTimeOffset.UtcNow;
        IReadOnlyList<Dictionary<string, string?>> rows = connector.ConnectorType switch
        {
            ConnectorType.QUICKBOOKS => await _qbClient.PullActualsAsync(connector.CountryCode, fiscalYear, 0, cancellationToken),
            ConnectorType.ERP => await _erpClient.PullActualsAsync(connector.CountryCode, fiscalYear, 0, cancellationToken),
            _ => []
        };

        var dryRun = await _pipeline.DryRunAsync(new IngestionDryRunRequest(
            connector.CountryCode,
            fiscalYear,
            datasetName,
            DataSourceChannel.INTEGRATION,
            IngestionMode.UPSERT,
            rows,
            SourceRef: $"SYNC:{connector.ConnectorType}:{started:yyyyMMddHHmmss}"), cancellationToken);

        if (!dryRun.Succeeded || dryRun.Data is null)
        {
            return AuthResult<SyncRunDto>.Fail(dryRun.StatusCode, dryRun.ErrorMessage ?? "Sync dry-run failed.");
        }

        var commit = await _pipeline.CommitAsync(dryRun.Data.BatchId, new IngestionCommitRequest(CommitValidOnly: true), cancellationToken);
        int created = commit.Data?.CreatedCount ?? 0;
        int updated = commit.Data?.UpdatedCount ?? 0;
        int rejected = dryRun.Data.ErrorRows;

        var run = new IntegrationSyncRun
        {
            Id = Guid.NewGuid(),
            ConnectorId = connector.Id,
            DatasetName = datasetName.ToUpperInvariant(),
            TriggerType = SyncTriggerType.MANUAL,
            Status = rejected > 0 ? SyncRunStatus.PARTIAL : SyncRunStatus.SUCCEEDED,
            StartedAtUtc = started,
            EndedAtUtc = DateTimeOffset.UtcNow,
            RowsRead = rows.Count,
            RowsCreated = created,
            RowsUpdated = updated,
            RowsRejected = rejected,
            TriggeredBy = _currentUser.Email ?? "SYSTEM"
        };

        connector.LastSyncAtUtc = run.EndedAtUtc;
        connector.HealthStatus = ConnectorHealthStatus.HEALTHY;
        _dbContext.IntegrationSyncRuns.Add(run);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return AuthResult<SyncRunDto>.Ok(new SyncRunDto(
            run.Id,
            run.ConnectorId,
            run.DatasetName,
            run.TriggerType,
            run.Status,
            run.StartedAtUtc,
            run.EndedAtUtc,
            run.RowsRead,
            run.RowsCreated,
            run.RowsUpdated,
            run.RowsRejected,
            run.ErrorSummary,
            run.TriggeredBy));
    }

    public async Task<AuthResult<IReadOnlyList<SyncRunDto>>> GetSyncRunsAsync(
        Guid? connectorId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<IntegrationSyncRun> q = _dbContext.IntegrationSyncRuns.AsNoTracking();
        if (connectorId.HasValue)
        {
            q = q.Where(r => r.ConnectorId == connectorId.Value);
        }

        var items = await q
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(100)
            .Select(r => new SyncRunDto(
                r.Id,
                r.ConnectorId,
                r.DatasetName,
                r.TriggerType,
                r.Status,
                r.StartedAtUtc,
                r.EndedAtUtc,
                r.RowsRead,
                r.RowsCreated,
                r.RowsUpdated,
                r.RowsRejected,
                r.ErrorSummary,
                r.TriggeredBy))
            .ToListAsync(cancellationToken);

        return AuthResult<IReadOnlyList<SyncRunDto>>.Ok(items);
    }

    public bool VerifyWebhookSignature(string payload, string signatureHeader, string timestampHeader, string secret)
    {
        if (!long.TryParse(timestampHeader, out long unixSeconds))
        {
            return false;
        }

        // Replay protection: reject timestamps older/newer than 5 minutes
        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(nowUnix - unixSeconds) > 300)
        {
            return false;
        }

        string signedPayload = $"{timestampHeader}.{payload}";
        byte[] expectedMac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signedPayload));
        string expectedHex = Convert.ToHexString(expectedMac).ToLowerInvariant();
        string actualHex = signatureHeader.Replace("sha256=", string.Empty, StringComparison.OrdinalIgnoreCase).Trim().ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex),
            Encoding.ASCII.GetBytes(actualHex));
    }
}
