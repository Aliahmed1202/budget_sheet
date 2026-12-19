using System.Security.Cryptography;
using System.Text;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Persistence.Seeding;

public class ReferenceDataSeeder
{
    private readonly AppDbContext _dbContext;

    public ReferenceDataSeeder(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SeedAsync(CancellationToken cancellationToken = default)
    {
        int insertedCount = 0;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // 1. Countries
        var existingCountryCodes = (await _dbContext.Countries
            .Select(c => c.CountryCode)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        foreach (var spec in ReferenceDataCatalog.Countries)
        {
            if (!existingCountryCodes.Contains(spec.CountryCode))
            {
                _dbContext.Countries.Add(new Country
                {
                    CountryCode = spec.CountryCode,
                    Name = spec.Name,
                    CurrencyCode = spec.CurrencyCode,
                    CurrencyDecimals = spec.CurrencyDecimals,
                    IsActive = true
                });
                insertedCount++;
            }
        }

        // 2. Country Tax & FX Rates (2026 & 2027)
        var existingTaxKeys = await _dbContext.CountryTaxFxRates
            .Select(r => new { r.CountryCode, r.FiscalYear })
            .ToListAsync(cancellationToken);
        var existingTaxSet = existingTaxKeys.Select(k => (k.CountryCode, k.FiscalYear)).ToHashSet();

        foreach (var spec in ReferenceDataCatalog.Countries)
        {
            foreach (int year in ReferenceDataCatalog.DefaultFiscalYears)
            {
                if (!existingTaxSet.Contains((spec.CountryCode, year)))
                {
                    _dbContext.CountryTaxFxRates.Add(new CountryTaxFxRate
                    {
                        Id = Guid.NewGuid(),
                        CountryCode = spec.CountryCode,
                        FiscalYear = year,
                        FxRateToUsd = spec.FxRateToUsd,
                        VatRate = spec.VatRate,
                        WhtRate = spec.WhtRate,
                        UpdatedAtUtc = now,
                        Source = DataSourceChannel.MANUAL,
                        SourceRef = "SEED_REFERENCE_V1",
                        ImportedBy = "SYSTEM_SEEDER",
                        ImportedAtUtc = now
                    });
                    insertedCount++;
                }
            }
        }

        // 3. 51 QuickBooks Accounts
        var existingQbCodes = (await _dbContext.QbAccounts
            .Select(q => q.Code)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        foreach (var qb in ReferenceDataCatalog.QbAccounts)
        {
            if (!existingQbCodes.Contains(qb.Code))
            {
                _dbContext.QbAccounts.Add(new QbAccount
                {
                    Code = qb.Code,
                    Name = qb.Name,
                    DisplayName = qb.DisplayName,
                    Category = qb.Category,
                    ColorGroup = qb.ColorGroup,
                    SortOrder = qb.SortOrder,
                    IsActive = qb.IsActive
                });
                insertedCount++;
            }
        }

        // 4. 29 Others Rate Card Items
        var existingRateKeys = await _dbContext.OthersRateCardItems
            .Select(r => new { r.Category, r.ItemType })
            .ToListAsync(cancellationToken);
        var existingRateSet = existingRateKeys.Select(k => (k.Category, k.ItemType)).ToHashSet();

        foreach (var item in ReferenceDataCatalog.OthersRateCardItems)
        {
            if (!existingRateSet.Contains((item.Category, item.ItemType)))
            {
                _dbContext.OthersRateCardItems.Add(new OthersRateCardItem
                {
                    Id = Guid.NewGuid(),
                    Category = item.Category,
                    ItemType = item.ItemType,
                    Description = item.Description,
                    QbAccountCode = item.QbAccountCode,
                    Unit = item.Unit,
                    SortOrder = item.SortOrder,
                    IsActive = item.IsActive
                });
                insertedCount++;
            }
        }

        // 5. Default QB Account Mappings
        var existingMappingCodes = (await _dbContext.QbAccountMappings
            .Select(m => m.QbAccountCode)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        foreach (var qb in ReferenceDataCatalog.QbAccounts)
        {
            if (!existingMappingCodes.Contains(qb.Code))
            {
                _dbContext.QbAccountMappings.Add(new QbAccountMapping
                {
                    Id = Guid.NewGuid(),
                    QbAccountCode = qb.Code,
                    QbAccountName = qb.DisplayName,
                    MetricCategory = ReferenceDataCatalog.MapQbCategoryToMetric(qb.Category),
                    IsActive = true,
                    UpdatedAtUtc = now,
                    Source = DataSourceChannel.MANUAL,
                    SourceRef = "SEED_REFERENCE_V1",
                    ImportedBy = "SYSTEM_SEEDER",
                    ImportedAtUtc = now
                });
                insertedCount++;
            }
        }

        if (insertedCount > 0)
        {
            string prevHash = await _dbContext.AuditEvents
                .OrderByDescending(a => a.SequenceNumber)
                .Select(a => a.Hash)
                .FirstOrDefaultAsync(cancellationToken) ?? new string('0', 64);

            string details = $"Seeded {insertedCount} reference data records (countries, Tax/FX, 51 QB accounts, 29 rate card items, default mappings).";
            string hash = ComputeAuditHash(prevHash, now, "SYSTEM_SEEDER", "ReferenceData", "GLOBAL", "REFERENCE_DATA_SEEDED", details);

            _dbContext.AuditEvents.Add(new AuditEvent
            {
                Id = Guid.NewGuid(),
                TimestampUtc = now,
                ActorId = null,
                ActorName = "SYSTEM_SEEDER",
                ActorRole = "SYSTEM",
                CountryCode = null,
                EntityType = "ReferenceData",
                EntityId = "GLOBAL",
                Action = "REFERENCE_DATA_SEEDED",
                Details = details,
                PrevHash = prevHash,
                Hash = hash
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return insertedCount;
    }

    private static string ComputeAuditHash(
        string prevHash,
        DateTimeOffset timestampUtc,
        string actorName,
        string entityType,
        string entityId,
        string action,
        string details)
    {
        string payload = $"{prevHash}|{timestampUtc.UtcDateTime:O}|{actorName}|{entityType}|{entityId}|{action}|{details}";
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
