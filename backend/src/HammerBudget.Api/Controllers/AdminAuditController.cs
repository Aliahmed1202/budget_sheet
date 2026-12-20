using HammerBudget.Api.Security;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/admin/audit")]
public class AdminAuditController : ControllerBase
{
    private readonly IAuditService _auditService;
    private readonly IAppDbContext _dbContext;

    public AdminAuditController(IAuditService auditService, IAppDbContext dbContext)
    {
        _auditService = auditService;
        _dbContext = dbContext;
    }

    [HttpGet("verify")]
    [Authorize(Policy = PermissionPolicyProvider.PolicyPrefix + Permissions.AuditVerify)]
    public async Task<ActionResult<AuditIntegrityResult>> VerifyIntegrity(CancellationToken cancellationToken)
    {
        AuditIntegrityResult result = await _auditService.VerifyIntegrityAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("events")]
    [Authorize(Roles = "SYSTEM_ADMIN,HIGH_BOARD")]
    public async Task<IActionResult> GetAuditEvents(
        [FromQuery] string? countryCode,
        [FromQuery] string? action,
        [FromQuery] int take = 100,
        CancellationToken cancellationToken = default)
    {
        int clampedTake = Math.Clamp(take, 1, 500);
        var query = _dbContext.AuditEvents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            string cc = countryCode.Trim().ToUpperInvariant();
            query = query.Where(e => e.CountryCode == cc);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            string act = action.Trim();
            query = query.Where(e => e.Action.Contains(act));
        }

        var events = await query
            .OrderByDescending(e => e.SequenceNumber)
            .Take(clampedTake)
            .Select(e => new
            {
                e.Id,
                e.SequenceNumber,
                e.TimestampUtc,
                e.ActorName,
                e.ActorRole,
                e.CountryCode,
                e.EntityType,
                e.EntityId,
                e.Action,
                e.Details
            })
            .ToListAsync(cancellationToken);

        return Ok(events);
    }
}
