using System.Text.Json;
using System.Text.Json.Serialization;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Persistence.Seeding;

public sealed class Benin2026DataSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly AppDbContext _dbContext;
    private readonly IAuditService _auditService;

    public Benin2026DataSeeder(AppDbContext dbContext, IAuditService auditService)
    {
        _dbContext = dbContext;
        _auditService = auditService;
    }

    public static string DefaultDataFilePath =>
        Path.Combine(AppContext.BaseDirectory, "Persistence", "Seeding", "Data", "benin2026.json");

    public static BeninSeedPayload LoadPayload(string? filePath = null)
    {
        string path = filePath ?? DefaultDataFilePath;
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Benin 2026 seed data file not found at '{path}'.", path);
        }

        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<BeninSeedPayload>(json, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize benin2026.json.");
    }

    public async Task<bool> SeedAsync(string? filePath = null, CancellationToken cancellationToken = default)
    {
        bool beninExists = await _dbContext.AnnualForecasts
            .IgnoreQueryFilters()
            .AnyAsync(f => f.CountryCode == "BJ" && f.FiscalYear == 2026 && f.ProjectLines.Any(), cancellationToken);

        if (beninExists)
        {
            await EnsureBlankDraftForecastsForOtherCountriesAsync(cancellationToken);
            return false;
        }

        BeninSeedPayload payload = LoadPayload(filePath);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // 1. Seed 14 Benin Projects
        var existingProjects = await _dbContext.Projects
            .IgnoreQueryFilters()
            .Where(p => p.CountryCode == "BJ" && !p.IsDeleted)
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var projectMap = new Dictionary<string, Project>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in payload.Projects)
        {
            if (existingProjects.TryGetValue(p.Code, out var existing))
            {
                projectMap[p.Id] = existing;
                continue;
            }

            var entity = new Project
            {
                Id = Guid.NewGuid(),
                Code = p.Code,
                CountryCode = "BJ",
                Customer = p.Customer,
                Name = p.Name,
                Sector = p.Sector,
                QbCostCenter = p.QbCostCenter,
                PaymentTermsValue = p.PaymentTermsValue,
                PaymentTermsUnit = ParseDurationUnit(p.PaymentTermsUnit),
                OpeningAccruedRevenueLocal = p.OpeningAccruedRevenueLocal,
                OpeningAccountsReceivableLocal = p.OpeningAccountsReceivableLocal,
                Status = ProjectStatus.ACTIVE,
                Source = DataSourceChannel.MANUAL,
                SourceRef = "SEED_BENIN_2026",
                ImportedBy = "SYSTEM_SEEDER",
                ImportedAtUtc = now
            };
            _dbContext.Projects.Add(entity);
            projectMap[p.Id] = entity;
        }

        // 2. Create or load BJ 2026 AnnualForecast
        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.CountryCode == "BJ" && f.FiscalYear == 2026, cancellationToken);

        if (forecast is null)
        {
            forecast = new AnnualForecast
            {
                Id = Guid.NewGuid(),
                CountryCode = "BJ",
                FiscalYear = 2026,
                Version = 1,
                Status = ForecastStatus.DRAFT,
                AssignedPreparerRole = UserRole.COUNTRY_MANAGER,
                UpdatedAtUtc = now
            };
            _dbContext.AnnualForecasts.Add(forecast);
        }

        // 3. Project Forecast Lines (14)
        foreach (var pl in payload.ProjectLines)
        {
            if (!projectMap.TryGetValue(pl.ProjectId, out var proj)) continue;

            decimal[] avgQty = Pad12(pl.MonthlyActivityCountOverride);
            decimal[] accInv = Pad12(pl.AccruedInvoicingScheduleLocal);

            var line = new ForecastProjectLine
            {
                Id = Guid.NewGuid(),
                ForecastId = forecast.Id,
                ProjectId = proj.Id,
                SalesInputMode = string.Equals(pl.SalesInputMode, "AVG_PRICE", StringComparison.OrdinalIgnoreCase)
                    ? SalesInputMode.AVG_PRICE
                    : SalesInputMode.ACTIVITY_DETAIL,
                AvgPriceLocal = pl.AvgPriceLocal ?? 0m,
                AvgQtyM01 = avgQty[0], AvgQtyM02 = avgQty[1], AvgQtyM03 = avgQty[2], AvgQtyM04 = avgQty[3],
                AvgQtyM05 = avgQty[4], AvgQtyM06 = avgQty[5], AvgQtyM07 = avgQty[6], AvgQtyM08 = avgQty[7],
                AvgQtyM09 = avgQty[8], AvgQtyM10 = avgQty[9], AvgQtyM11 = avgQty[10], AvgQtyM12 = avgQty[11],
                PaymentTermsValue = pl.PaymentTermsValue ?? proj.PaymentTermsValue,
                PaymentTermsUnit = ParseDurationUnit(pl.PaymentTermsUnit ?? proj.PaymentTermsUnit.ToString()),
                AccruedInvM01 = accInv[0], AccruedInvM02 = accInv[1], AccruedInvM03 = accInv[2], AccruedInvM04 = accInv[3],
                AccruedInvM05 = accInv[4], AccruedInvM06 = accInv[5], AccruedInvM07 = accInv[6], AccruedInvM08 = accInv[7],
                AccruedInvM09 = accInv[8], AccruedInvM10 = accInv[9], AccruedInvM11 = accInv[10], AccruedInvM12 = accInv[11],
                OpenAssumptions = pl.OpenAssumptions,
                Source = DataSourceChannel.MANUAL,
                SourceRef = "SEED_BENIN_2026",
                ImportedBy = "SYSTEM_SEEDER",
                ImportedAtUtc = now
            };

            foreach (var act in pl.Activities ?? [])
            {
                decimal[] q = Pad12(act.MonthlyQty);
                line.SiteTypes.Add(new ForecastSiteType
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    TypeCode = act.TypeCode,
                    Description = act.Description ?? act.TypeCode,
                    UnitPriceLocal = act.UnitPriceLocal,
                    M01 = q[0], M02 = q[1], M03 = q[2], M04 = q[3], M05 = q[4], M06 = q[5],
                    M07 = q[6], M08 = q[7], M09 = q[8], M10 = q[9], M11 = q[10], M12 = q[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            foreach (var sub in pl.SubcoLines ?? [])
            {
                line.SubcoLines.Add(new ForecastSubcoLine
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    SiteTypeCode = sub.SiteTypeCode,
                    Description = sub.Description ?? string.Empty,
                    SubcoPct = sub.SubcoPct,
                    AvgCostLocal = sub.AvgCostLocal,
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            foreach (var mat in pl.MaterialLines ?? [])
            {
                line.MaterialLines.Add(new ForecastMaterialLine
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    SiteTypeCode = mat.SiteTypeCode,
                    ItemDescription = mat.ItemDescription ?? string.Empty,
                    UnitsPerSite = mat.UnitsPerSite,
                    UnitCostLocal = mat.UnitCostLocal,
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            foreach (var oth in pl.CogsOtherDetails ?? [])
            {
                decimal[] q = Pad12(oth.MonthlyQty);
                line.CogsOtherDetails.Add(new ForecastCogsOtherDetail
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    Category = oth.Category,
                    ItemType = oth.ItemType,
                    Description = oth.Description ?? oth.ItemType,
                    QbAccountCode = ExtractQbCode(oth.QbAccount),
                    Unit = oth.Unit ?? string.Empty,
                    IsUsed = q.Any(v => v != 0m) && oth.UnitRateLocal != 0m,
                    UnitRateLocal = oth.UnitRateLocal,
                    M01 = q[0], M02 = q[1], M03 = q[2], M04 = q[3], M05 = q[4], M06 = q[5],
                    M07 = q[6], M08 = q[7], M09 = q[8], M10 = q[9], M11 = q[10], M12 = q[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            foreach (var misc in pl.MiscLines ?? [])
            {
                decimal[] amt = Pad12(misc.MonthlyAmountLocal);
                line.MiscLines.Add(new ForecastMiscLine
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    Description = misc.Description ?? string.Empty,
                    QbAccountCode = ExtractQbCode(misc.QbAccount),
                    M01 = amt[0], M02 = amt[1], M03 = amt[2], M04 = amt[3], M05 = amt[4], M06 = amt[5],
                    M07 = amt[6], M08 = amt[7], M09 = amt[8], M10 = amt[9], M11 = amt[10], M12 = amt[11],
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            foreach (var ms in pl.Milestones ?? [])
            {
                line.Milestones.Add(new ForecastMilestone
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = line.Id,
                    SlotOrder = ms.Order,
                    BillingPct = ms.BillingPct,
                    DurationValue = ms.DurationValue,
                    DurationUnit = ParseDurationUnit(ms.DurationUnit),
                    Source = DataSourceChannel.MANUAL, SourceRef = "SEED_BENIN_2026", ImportedBy = "SYSTEM_SEEDER", ImportedAtUtc = now
                });
            }

            forecast.ProjectLines.Add(line);
        }

        // 4. Resource Lines (215)
        foreach (var r in payload.ResourceLines)
        {
            ResourceAllocationType alloc = r.ProjectId switch
            {
                "GA" => ResourceAllocationType.GA,
                "UNASSIGNED" or null or "" => ResourceAllocationType.UNASSIGNED,
                _ => ResourceAllocationType.PROJECT
            };

            Guid? resolvedProjectId = alloc == ResourceAllocationType.PROJECT && projectMap.TryGetValue(r.ProjectId!, out var proj)
                ? proj.Id
                : null;
            if (alloc == ResourceAllocationType.PROJECT && !resolvedProjectId.HasValue)
            {
                alloc = ResourceAllocationType.UNASSIGNED;
            }

            forecast.ResourceLines.Add(new ForecastResourceLine
            {
                Id = Guid.NewGuid(),
                ForecastId = forecast.Id,
                AllocationType = alloc,
                ProjectId = resolvedProjectId,
                EmployeeId = r.EmployeeId,
                FullName = r.Name,
                Position = r.Position ?? string.Empty,
                StartMonth = r.StartMonth,
                EndMonth = r.EndMonth,
                NetSalaryLocal = r.NetSalaryLocal,
                SalaryTaxLocal = r.SalaryTaxLocal,
                SocInsEmpLocal = r.SocialInsEmployeeLocal,
                SocInsCoLocal = r.SocialInsCompanyLocal,
                TrainingAmountLocal = r.TrainingAmountLocal,
                TrainingMonth = r.TrainingMonth ?? 0,
                CoursesAmountLocal = r.CoursesAmountLocal,
                CoursesMonth = r.CoursesMonth ?? 0,
                Source = DataSourceChannel.MANUAL,
                SourceRef = "SEED_BENIN_2026",
                ImportedBy = "SYSTEM_SEEDER",
                ImportedAtUtc = now
            });
        }

        // 5. Country G&A Lines (28)
        foreach (var ga in payload.GaLines)
        {
            decimal[] amt = Pad12(ga.MonthlyAmountLocal);
            forecast.GaLines.Add(new ForecastGaLine
            {
                Id = Guid.NewGuid(),
                ForecastId = forecast.Id,
                Department = ga.Department ?? "General",
                Category = ga.Category ?? "General",
                QbAccountCode = ExtractQbCode(ga.QbAccount),
                M01 = amt[0], M02 = amt[1], M03 = amt[2], M04 = amt[3], M05 = amt[4], M06 = amt[5],
                M07 = amt[6], M08 = amt[7], M09 = amt[8], M10 = amt[9], M11 = amt[10], M12 = amt[11],
                Source = DataSourceChannel.MANUAL,
                SourceRef = "SEED_BENIN_2026",
                ImportedBy = "SYSTEM_SEEDER",
                ImportedAtUtc = now
            });
        }

        // 6. Cash Flow Input
        decimal[] invOut = Pad12(payload.CashFlowAssumptions?.MonthlyInvestingOutflowLocal);
        decimal[] finIn = Pad12(payload.CashFlowAssumptions?.MonthlyFinanceInflowLocal);
        decimal[] finOut = Pad12(payload.CashFlowAssumptions?.MonthlyFinanceOutflowLocal);
        forecast.CashFlowInput = new ForecastCashFlowInput
        {
            Id = Guid.NewGuid(),
            ForecastId = forecast.Id,
            OpeningCashLocal = payload.CashFlowAssumptions?.OpeningCashLocal ?? 0m,
            InvestingOutflowM01 = invOut[0], InvestingOutflowM02 = invOut[1], InvestingOutflowM03 = invOut[2], InvestingOutflowM04 = invOut[3],
            InvestingOutflowM05 = invOut[4], InvestingOutflowM06 = invOut[5], InvestingOutflowM07 = invOut[6], InvestingOutflowM08 = invOut[7],
            InvestingOutflowM09 = invOut[8], InvestingOutflowM10 = invOut[9], InvestingOutflowM11 = invOut[10], InvestingOutflowM12 = invOut[11],
            FinanceInflowM01 = finIn[0], FinanceInflowM02 = finIn[1], FinanceInflowM03 = finIn[2], FinanceInflowM04 = finIn[3],
            FinanceInflowM05 = finIn[4], FinanceInflowM06 = finIn[5], FinanceInflowM07 = finIn[6], FinanceInflowM08 = finIn[7],
            FinanceInflowM09 = finIn[8], FinanceInflowM10 = finIn[9], FinanceInflowM11 = finIn[10], FinanceInflowM12 = finIn[11],
            FinanceOutflowM01 = finOut[0], FinanceOutflowM02 = finOut[1], FinanceOutflowM03 = finOut[2], FinanceOutflowM04 = finOut[3],
            FinanceOutflowM05 = finOut[4], FinanceOutflowM06 = finOut[5], FinanceOutflowM07 = finOut[6], FinanceOutflowM08 = finOut[7],
            FinanceOutflowM09 = finOut[8], FinanceOutflowM10 = finOut[9], FinanceOutflowM11 = finOut[10], FinanceOutflowM12 = finOut[11],
            Source = DataSourceChannel.MANUAL,
            SourceRef = "SEED_BENIN_2026",
            ImportedBy = "SYSTEM_SEEDER",
            ImportedAtUtc = now
        };

        await _dbContext.SaveChangesAsync(cancellationToken);
        await EnsureBlankDraftForecastsForOtherCountriesAsync(cancellationToken);

        await _auditService.WriteAsync(new AuditWriteRequest(
            "AnnualForecast",
            forecast.Id.ToString(),
            "BENIN_2026_SEEDED",
            $"Seeded Benin 2026 dataset ({payload.Projects.Count} projects, {payload.ResourceLines.Count} staff, {payload.GaLines.Count} G&A lines) and blank drafts for other countries.",
            "BJ",
            ActorNameOverride: "SYSTEM_SEEDER",
            ActorRoleOverride: "SYSTEM"), cancellationToken);

        return true;
    }

    private async Task EnsureBlankDraftForecastsForOtherCountriesAsync(CancellationToken cancellationToken)
    {
        List<string> countryCodes = await _dbContext.Countries
            .AsNoTracking()
            .Where(c => c.IsActive && c.CountryCode != "BJ")
            .Select(c => c.CountryCode)
            .ToListAsync(cancellationToken);

        HashSet<string> existing2026 = (await _dbContext.AnnualForecasts
            .IgnoreQueryFilters()
            .Where(f => f.FiscalYear == 2026)
            .Select(f => f.CountryCode)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        bool added = false;
        foreach (string cc in countryCodes)
        {
            if (!existing2026.Contains(cc))
            {
                _dbContext.AnnualForecasts.Add(new AnnualForecast
                {
                    Id = Guid.NewGuid(),
                    CountryCode = cc,
                    FiscalYear = 2026,
                    Version = 1,
                    Status = ForecastStatus.DRAFT,
                    AssignedPreparerRole = UserRole.COUNTRY_MANAGER,
                    UpdatedAtUtc = now
                });
                added = true;
            }
        }

        if (added)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static DurationUnit ParseDurationUnit(string? unit) =>
        string.Equals(unit, "DAYS", StringComparison.OrdinalIgnoreCase) ? DurationUnit.DAYS : DurationUnit.MONTHS;

    private static decimal[] Pad12(IReadOnlyList<decimal>? source)
    {
        var arr = new decimal[12];
        if (source is null) return arr;
        for (int i = 0; i < Math.Min(12, source.Count); i++) arr[i] = source[i];
        return arr;
    }

    private static string ExtractQbCode(string? qbAccount)
    {
        if (string.IsNullOrWhiteSpace(qbAccount)) return "2041";
        string token = qbAccount.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return token.Length <= 16 ? token : token[..16];
    }

    public sealed class BeninSeedPayload
    {
        public List<SeedProject> Projects { get; set; } = [];
        public List<SeedResource> ResourceLines { get; set; } = [];
        public List<SeedGa> GaLines { get; set; } = [];
        public List<SeedProjectLine> ProjectLines { get; set; } = [];
        public SeedCashFlow? CashFlowAssumptions { get; set; }
    }

    public sealed class SeedProject
    {
        public string Id { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Sector { get; set; } = string.Empty;
        public string QbCostCenter { get; set; } = string.Empty;
        public decimal PaymentTermsValue { get; set; }
        public string? PaymentTermsUnit { get; set; }
        public decimal OpeningAccruedRevenueLocal { get; set; }
        public decimal OpeningAccountsReceivableLocal { get; set; }
    }

    public sealed class SeedResource
    {
        public string? ProjectId { get; set; }
        public string EmployeeId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Position { get; set; }
        public int StartMonth { get; set; }
        public int EndMonth { get; set; }
        public decimal NetSalaryLocal { get; set; }
        public decimal SalaryTaxLocal { get; set; }
        public decimal SocialInsEmployeeLocal { get; set; }
        public decimal SocialInsCompanyLocal { get; set; }
        public decimal TrainingAmountLocal { get; set; }
        public int? TrainingMonth { get; set; }
        public decimal CoursesAmountLocal { get; set; }
        public int? CoursesMonth { get; set; }
    }

    public sealed class SeedGa
    {
        public string? Department { get; set; }
        public string? Category { get; set; }
        public string? QbAccount { get; set; }
        public List<decimal> MonthlyAmountLocal { get; set; } = [];
    }

    public sealed class SeedProjectLine
    {
        public string ProjectId { get; set; } = string.Empty;
        public string SalesInputMode { get; set; } = "ACTIVITY_DETAIL";
        public decimal? AvgPriceLocal { get; set; }
        public List<decimal>? MonthlyActivityCountOverride { get; set; }
        public decimal? PaymentTermsValue { get; set; }
        public string? PaymentTermsUnit { get; set; }
        public List<decimal>? AccruedInvoicingScheduleLocal { get; set; }
        public string? OpenAssumptions { get; set; }
        public List<SeedSiteType>? Activities { get; set; }
        public List<SeedSubco>? SubcoLines { get; set; }
        public List<SeedMaterial>? MaterialLines { get; set; }
        public List<SeedOther>? CogsOtherDetails { get; set; }
        public List<SeedMisc>? MiscLines { get; set; }
        public List<SeedMilestone>? Milestones { get; set; }
    }

    public sealed class SeedSiteType
    {
        public string TypeCode { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal UnitPriceLocal { get; set; }
        public List<decimal> MonthlyQty { get; set; } = [];
    }

    public sealed class SeedSubco
    {
        public string SiteTypeCode { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal SubcoPct { get; set; }
        public decimal AvgCostLocal { get; set; }
    }

    public sealed class SeedMaterial
    {
        public string SiteTypeCode { get; set; } = string.Empty;
        public string? ItemDescription { get; set; }
        public decimal UnitsPerSite { get; set; }
        public decimal UnitCostLocal { get; set; }
    }

    public sealed class SeedOther
    {
        public string Category { get; set; } = string.Empty;
        public string ItemType { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? QbAccount { get; set; }
        public string? Unit { get; set; }
        public decimal UnitRateLocal { get; set; }
        public List<decimal> MonthlyQty { get; set; } = [];
    }

    public sealed class SeedMisc
    {
        public string? Description { get; set; }
        public string? QbAccount { get; set; }
        public List<decimal> MonthlyAmountLocal { get; set; } = [];
    }

    public sealed class SeedMilestone
    {
        public int Order { get; set; }
        public decimal BillingPct { get; set; }
        public decimal DurationValue { get; set; }
        public string? DurationUnit { get; set; }
    }

    public sealed class SeedCashFlow
    {
        public decimal OpeningCashLocal { get; set; }
        public List<decimal>? MonthlyInvestingOutflowLocal { get; set; }
        public List<decimal>? MonthlyFinanceInflowLocal { get; set; }
        public List<decimal>? MonthlyFinanceOutflowLocal { get; set; }
    }
}
