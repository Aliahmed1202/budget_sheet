using HammerBudget.Api.Security;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Ingestion;
using HammerBudget.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/integrations")]
[Authorize]
public class IntegrationsController : ControllerBase
{
    private readonly IConnectorService _connectorService;

    public IntegrationsController(IConnectorService connectorService)
    {
        _connectorService = connectorService;
    }

    [HttpGet("connectors")]
    public async Task<IActionResult> GetConnectors([FromQuery] string? countryCode, CancellationToken cancellationToken) =>
        ToActionResult(await _connectorService.GetConnectorsAsync(countryCode, cancellationToken));

    [HttpPost("connectors/{id:guid}/test")]
    [Authorize(Policy = PermissionPolicyProvider.PolicyPrefix + Permissions.AdminConfig)]
    public async Task<IActionResult> TestConnection(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _connectorService.TestConnectionAsync(id, cancellationToken));

    [HttpPost("connectors/{id:guid}/sync")]
    public async Task<IActionResult> SyncNow(
        Guid id,
        [FromQuery] string datasetName = DatasetNames.Actuals,
        [FromQuery] int fiscalYear = 2026,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _connectorService.SyncNowAsync(id, datasetName, fiscalYear, cancellationToken));

    [HttpGet("runs")]
    public async Task<IActionResult> GetSyncRuns([FromQuery] Guid? connectorId, CancellationToken cancellationToken) =>
        ToActionResult(await _connectorService.GetSyncRunsAsync(connectorId, cancellationToken));

    private IActionResult ToActionResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
