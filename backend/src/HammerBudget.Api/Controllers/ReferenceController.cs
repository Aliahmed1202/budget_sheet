using HammerBudget.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/reference")]
public class ReferenceController : ControllerBase
{
    private readonly IAppDbContext _dbContext;

    public ReferenceController(IAppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("countries")]
    public async Task<IActionResult> GetCountries(CancellationToken cancellationToken)
    {
        var countries = await _dbContext.Countries
            .AsNoTracking()
            .Include(c => c.TaxFxRates)
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.CountryCode,
                c.Name,
                c.CurrencyCode,
                c.CurrencyDecimals,
                c.IsActive,
                TaxFxRates = c.TaxFxRates
                    .OrderBy(r => r.FiscalYear)
                    .Select(r => new
                    {
                        r.FiscalYear,
                        r.FxRateToUsd,
                        r.VatRate,
                        r.WhtRate
                    })
            })
            .ToListAsync(cancellationToken);

        return Ok(countries);
    }

    [HttpGet("qb-accounts")]
    public async Task<IActionResult> GetQbAccounts(CancellationToken cancellationToken)
    {
        var accounts = await _dbContext.QbAccounts
            .AsNoTracking()
            .OrderBy(a => a.SortOrder)
            .Select(a => new
            {
                a.Code,
                a.Name,
                a.DisplayName,
                Category = a.Category.ToString(),
                a.ColorGroup,
                a.SortOrder,
                a.IsActive
            })
            .ToListAsync(cancellationToken);

        return Ok(accounts);
    }

    [HttpGet("rate-card")]
    public async Task<IActionResult> GetRateCard(CancellationToken cancellationToken)
    {
        var items = await _dbContext.OthersRateCardItems
            .AsNoTracking()
            .OrderBy(i => i.SortOrder)
            .Select(i => new
            {
                i.Id,
                i.Category,
                i.ItemType,
                i.Description,
                i.QbAccountCode,
                i.Unit,
                i.SortOrder,
                i.IsActive
            })
            .ToListAsync(cancellationToken);

        return Ok(items);
    }
}
