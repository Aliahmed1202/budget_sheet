using System.Text.Json;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/ingest")]
public class IngestController : ControllerBase
{
    private readonly IAppDbContext _dbContext;
    private readonly ITokenService _tokenService;
    private readonly IIngestionPipeline _pipeline;
    private readonly IConnectorService _connectorService;
    private readonly ISecretEncryptionService _encryption;

    public IngestController(
        IAppDbContext dbContext,
        ITokenService tokenService,
        IIngestionPipeline pipeline,
        IConnectorService connectorService,
        ISecretEncryptionService encryption)
    {
        _dbContext = dbContext;
        _tokenService = tokenService;
        _pipeline = pipeline;
        _connectorService = connectorService;
        _encryption = encryption;
    }

    [HttpPost("push")]
    [AllowAnonymous]
    public async Task<IActionResult> Push(
        [FromBody] PushIngestionRequest request,
        CancellationToken cancellationToken)
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var apiKeyValues) || string.IsNullOrWhiteSpace(apiKeyValues.ToString()))
        {
            return Unauthorized(new ProblemDetails { Title = "Missing X-Api-Key header." });
        }

        string rawKey = apiKeyValues.ToString().Trim();
        string keyHash = _tokenService.HashToken(rawKey);
        ApiClient? client = await _dbContext.ApiClients
            .FirstOrDefaultAsync(c => c.KeyHash == keyHash && !c.IsRevoked, cancellationToken);

        if (client is null)
        {
            return Unauthorized(new ProblemDetails { Title = "Invalid or revoked API key." });
        }

        HashSet<string> allowedCountries = client.AllowedCountryCodesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> allowedDatasets = client.AllowedDatasetsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if ((!allowedCountries.Contains("*") && !allowedCountries.Contains(request.CountryCode)) ||
            (!allowedDatasets.Contains("*") && !allowedDatasets.Contains(request.DatasetName)))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails { Title = "API client scope does not permit this country or dataset." });
        }

        client.LastUsedAtUtc = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var dryRun = await _pipeline.DryRunAsync(new IngestionDryRunRequest(
            request.CountryCode,
            request.FiscalYear,
            request.DatasetName,
            DataSourceChannel.INTEGRATION,
            request.Mode,
            request.Rows,
            SourceRef: request.ExternalBatchRef ?? $"API_PUSH:{client.KeyPrefix}"), cancellationToken);

        if (!dryRun.Succeeded || dryRun.Data is null)
        {
            return Problem(dryRun.ErrorMessage, statusCode: dryRun.StatusCode);
        }

        if (dryRun.Data.ErrorRows > 0)
        {
            return UnprocessableEntity(dryRun.Data);
        }

        var commit = await _pipeline.CommitAsync(dryRun.Data.BatchId, new IngestionCommitRequest(false), cancellationToken);
        return commit.Succeeded
            ? Ok(commit.Data)
            : Problem(commit.ErrorMessage, statusCode: commit.StatusCode);
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook(CancellationToken cancellationToken)
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var keyPrefixHeader) ||
            !Request.Headers.TryGetValue("X-Webhook-Signature", out var sigHeader) ||
            !Request.Headers.TryGetValue("X-Webhook-Timestamp", out var tsHeader))
        {
            return Unauthorized(new ProblemDetails { Title = "Missing webhook authentication headers." });
        }

        using var reader = new StreamReader(Request.Body);
        string rawBody = await reader.ReadToEndAsync(cancellationToken);

        string keyHash = _tokenService.HashToken(keyPrefixHeader.ToString().Trim());
        ApiClient? client = await _dbContext.ApiClients
            .FirstOrDefaultAsync(c => c.KeyHash == keyHash && !c.IsRevoked, cancellationToken);

        if (client is null || string.IsNullOrWhiteSpace(client.HmacSecretEncrypted))
        {
            return Unauthorized(new ProblemDetails { Title = "Invalid webhook client." });
        }

        string secret = _encryption.Decrypt(client.HmacSecretEncrypted);
        if (!_connectorService.VerifyWebhookSignature(rawBody, sigHeader.ToString(), tsHeader.ToString(), secret))
        {
            return Unauthorized(new ProblemDetails { Title = "Invalid or expired webhook HMAC signature." });
        }

        PushIngestionRequest? payload = JsonSerializer.Deserialize<PushIngestionRequest>(rawBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (payload is null)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid webhook payload." });
        }

        var dryRun = await _pipeline.DryRunAsync(new IngestionDryRunRequest(
            payload.CountryCode,
            payload.FiscalYear,
            payload.DatasetName,
            DataSourceChannel.INTEGRATION,
            payload.Mode,
            payload.Rows,
            SourceRef: payload.ExternalBatchRef ?? $"WEBHOOK:{client.KeyPrefix}"), cancellationToken);

        if (!dryRun.Succeeded || dryRun.Data is null)
        {
            return Problem(dryRun.ErrorMessage, statusCode: dryRun.StatusCode);
        }

        var commit = await _pipeline.CommitAsync(dryRun.Data.BatchId, new IngestionCommitRequest(false), cancellationToken);
        return commit.Succeeded ? Ok(commit.Data) : Problem(commit.ErrorMessage, statusCode: commit.StatusCode);
    }
}
