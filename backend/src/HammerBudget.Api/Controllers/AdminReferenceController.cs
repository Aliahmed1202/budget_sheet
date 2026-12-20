using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Api.Controllers;

public sealed record UpdateTaxFxRequest(decimal FxRateToUsd, decimal VatRate, decimal WhtRate);

[ApiController]
[Authorize(Roles = "SYSTEM_ADMIN")]
[Route("api/v1/admin/reference")]
public sealed class AdminReferenceController : ControllerBase
{
    private readonly IAppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public AdminReferenceController(
        IAppDbContext dbContext,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _audit = audit;
    }

    [HttpPut("tax-fx/{countryCode}/{fiscalYear:int}")]
    public async Task<IActionResult> UpdateTaxFx(
        string countryCode,
        int fiscalYear,
        [FromBody] UpdateTaxFxRequest request,
        CancellationToken cancellationToken)
    {
        if (request.FxRateToUsd <= 0m)
        {
            return Problem("FxRateToUsd must be greater than zero.", statusCode: 422);
        }
        if (request.VatRate < 0m || request.VatRate > 1m || request.WhtRate < 0m || request.WhtRate > 1m)
        {
            return Problem("VatRate and WhtRate must be between 0 and 1.", statusCode: 422);
        }

        string cc = countryCode.Trim().ToUpperInvariant();
        Country? country = await _dbContext.Countries
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CountryCode == cc && c.IsActive, cancellationToken);
        if (country is null)
        {
            return Problem($"Country '{cc}' not found.", statusCode: 404);
        }

        CountryTaxFxRate? rate = await _dbContext.CountryTaxFxRates
            .FirstOrDefaultAsync(r => r.CountryCode == cc && r.FiscalYear == fiscalYear, cancellationToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (rate is null)
        {
            rate = new CountryTaxFxRate
            {
                Id = Guid.NewGuid(),
                CountryCode = cc,
                FiscalYear = fiscalYear,
                FxRateToUsd = request.FxRateToUsd,
                VatRate = request.VatRate,
                WhtRate = request.WhtRate,
                UpdatedAtUtc = now,
                Source = DataSourceChannel.MANUAL,
                ImportedBy = _currentUser.Email,
                ImportedAtUtc = now
            };
            _dbContext.CountryTaxFxRates.Add(rate);
        }
        else
        {
            rate.FxRateToUsd = request.FxRateToUsd;
            rate.VatRate = request.VatRate;
            rate.WhtRate = request.WhtRate;
            rate.UpdatedAtUtc = now;
            rate.ImportedBy = _currentUser.Email;
            rate.ImportedAtUtc = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "CountryTaxFxRate",
            EntityId: rate.Id.ToString(),
            Action: "TAX_FX_UPDATED",
            Details: $"Updated {cc} {fiscalYear}: FX={rate.FxRateToUsd}, VAT={rate.VatRate}, WHT={rate.WhtRate}",
            CountryCode: cc), cancellationToken);

        return Ok(new
        {
            rate.CountryCode,
            rate.FiscalYear,
            rate.FxRateToUsd,
            rate.VatRate,
            rate.WhtRate,
            rate.UpdatedAtUtc
        });
    }
}
