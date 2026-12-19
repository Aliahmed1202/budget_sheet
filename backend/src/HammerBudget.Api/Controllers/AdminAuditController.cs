using HammerBudget.Api.Security;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/admin/audit")]
public class AdminAuditController : ControllerBase
{
    private readonly IAuditService _auditService;

    public AdminAuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    [HttpGet("verify")]
    [Authorize(Policy = PermissionPolicyProvider.PolicyPrefix + Permissions.AuditVerify)]
    public async Task<ActionResult<AuditIntegrityResult>> VerifyIntegrity(CancellationToken cancellationToken)
    {
        AuditIntegrityResult result = await _auditService.VerifyIntegrityAsync(cancellationToken);
        return Ok(result);
    }
}
