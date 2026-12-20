using System.Globalization;
using System.Text.Json;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Ingestion;

public sealed class IngestionPipeline : IIngestionPipeline
{
    private static readonly IReadOnlyDictionary<DataSourceChannel, int> DefaultPrecedence =
        new Dictionary<DataSourceChannel, int>
        {
            [DataSourceChannel.MANUAL] = 3,
            [DataSourceChannel.EXCEL] = 2,
            [DataSourceChannel.INTEGRATION] = 1
        };

    private static readonly HashSet<string> AllowedMiscQbCodes = new(StringComparer.Ordinal)
    {
        "2004", "2005", "2007", "20082", "20083", "20091", "20092", "2011", "2012",
        "2013", "2016", "2018", "20201", "20202", "2021", "2022", "20231", "20232",
        "20233", "2026", "2027", "2028", "20292", "20293", "20323", "2033", "2036",
        "20372", "20373", "20374", "2038", "2039", "2040", "2041", "2043", "2044"
    };

    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public IngestionPipeline(AppDbContext dbContext, ICurrentUserService currentUser, IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<AuthResult<IngestionDryRunResult>> DryRunAsync(
        IngestionDryRunRequest request,
        CancellationToken cancellationToken = default)
    {
        string dataset = request.DatasetName.Trim().ToUpperInvariant();
        if (!DatasetNames.All.Contains(dataset))
        {
            return AuthResult<IngestionDryRunResult>.Fail(400, $"Unsupported dataset '{request.DatasetName}'.");
        }

        string countryCode = request.CountryCode.Trim().ToUpperInvariant();
        var authErr = await AuthorizeAndGuardStateAsync(countryCode, request.FiscalYear, dataset, cancellationToken);
        if (authErr is not null)
        {
            return AuthResult<IngestionDryRunResult>.Fail(authErr.Value.Status, authErr.Value.Message);
        }

        bool isDuplicateFile = !string.IsNullOrWhiteSpace(request.FileHashSha256) &&
            await _dbContext.IngestionBatches.AsNoTracking().AnyAsync(
                b => b.CountryCode == countryCode &&
                     b.FiscalYear == request.FiscalYear &&
                     b.DatasetName == dataset &&
                     b.FileHashSha256 == request.FileHashSha256 &&
                     b.Status == IngestionBatchStatus.COMMITTED,
                cancellationToken);

        var errors = new List<IngestionRowError>();
        if (isDuplicateFile)
        {
            errors.Add(new IngestionRowError(0, "File", "WARNING", "A file with the exact same SHA-256 hash was already committed."));
        }

        var normalizedRows = request.Rows.Select(SanitizeRow).ToList();
        await ValidateDatasetRowsAsync(countryCode, request.FiscalYear, dataset, normalizedRows, errors, cancellationToken);

        int errorRows = errors.Where(e => e.Severity == "ERROR" && e.RowNumber > 0).Select(e => e.RowNumber).Distinct().Count();
        int warningRows = errors.Where(e => e.Severity == "WARNING" && e.RowNumber > 0).Select(e => e.RowNumber).Distinct().Count();
        int validRows = Math.Max(0, normalizedRows.Count - errorRows);

        var payloadSnapshot = new StoredBatchPayload(normalizedRows, errors);
        var batch = new IngestionBatch
        {
            Id = Guid.NewGuid(),
            CountryCode = countryCode,
            FiscalYear = request.FiscalYear,
            DatasetName = dataset,
            Channel = request.Channel,
            Mode = request.Mode,
            Status = IngestionBatchStatus.DRY_RUN,
            FileName = request.FileName,
            FileHashSha256 = request.FileHashSha256,
            TotalRows = normalizedRows.Count,
            ValidRows = validRows,
            WarningRows = warningRows,
            ErrorRows = errorRows,
            ErrorReportJson = JsonSerializer.Serialize(payloadSnapshot),
            InitiatedBy = _currentUser.Email ?? request.SourceRef ?? "SYSTEM",
            InitiatedAtUtc = DateTimeOffset.UtcNow
        };

        _dbContext.IngestionBatches.Add(batch);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return AuthResult<IngestionDryRunResult>.Ok(new IngestionDryRunResult(
            batch.Id,
            dataset,
            request.Channel,
            request.Mode,
            batch.TotalRows,
            batch.ValidRows,
            batch.WarningRows,
            batch.ErrorRows,
            isDuplicateFile,
            errors));
    }

    public async Task<AuthResult<IngestionCommitResult>> CommitAsync(
        Guid batchId,
        IngestionCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        IngestionBatch? batch = await _dbContext.IngestionBatches
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken);

        if (batch is null)
        {
            return AuthResult<IngestionCommitResult>.Fail(404, "Ingestion batch not found.");
        }

        if (batch.Status != IngestionBatchStatus.DRY_RUN)
        {
            return AuthResult<IngestionCommitResult>.Fail(409, $"Batch is already in state {batch.Status}.");
        }

        var authErr = await AuthorizeAndGuardStateAsync(batch.CountryCode, batch.FiscalYear, batch.DatasetName, cancellationToken);
        if (authErr is not null)
        {
            return AuthResult<IngestionCommitResult>.Fail(authErr.Value.Status, authErr.Value.Message);
        }

        var payload = string.IsNullOrWhiteSpace(batch.ErrorReportJson)
            ? new StoredBatchPayload([], [])
            : JsonSerializer.Deserialize<StoredBatchPayload>(batch.ErrorReportJson) ?? new StoredBatchPayload([], []);

        var invalidRowNumbers = payload.Errors
            .Where(e => e.Severity == "ERROR" && e.RowNumber > 0)
            .Select(e => e.RowNumber)
            .ToHashSet();

        if (invalidRowNumbers.Count > 0 && !request.CommitValidOnly)
        {
            return AuthResult<IngestionCommitResult>.Fail(
                422,
                $"Batch contains {invalidRowNumbers.Count} invalid row(s). Fix errors or pass CommitValidOnly=true.");
        }

        var rowsToApply = new List<Dictionary<string, string?>>();
        for (int i = 0; i < payload.Rows.Count; i++)
        {
            if (!invalidRowNumbers.Contains(i + 1))
            {
                rowsToApply.Add(payload.Rows[i]);
            }
        }

        var (created, updated, rejected, rollbackJson) = await ApplyRowsAtomicallyAsync(batch, rowsToApply, cancellationToken);

        batch.CreatedCount = created;
        batch.UpdatedCount = updated;
        batch.RollbackSnapshotJson = rollbackJson;
        batch.Status = invalidRowNumbers.Count > 0 ? IngestionBatchStatus.PARTIAL : IngestionBatchStatus.COMMITTED;
        batch.CommittedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "IngestionBatch",
            batch.Id.ToString(),
            "INGESTION_COMMITTED",
            $"Committed {batch.DatasetName} via {batch.Channel} ({batch.Mode}): created={created}, updated={updated}, rejected={rejected + invalidRowNumbers.Count}.",
            batch.CountryCode), cancellationToken);

        return AuthResult<IngestionCommitResult>.Ok(new IngestionCommitResult(
            batch.Id,
            batch.Status,
            created,
            updated,
            rejected + invalidRowNumbers.Count));
    }

    public async Task<AuthResult<bool>> RollbackAsync(Guid batchId, CancellationToken cancellationToken = default)
    {
        IngestionBatch? batch = await _dbContext.IngestionBatches
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken);

        if (batch is null)
        {
            return AuthResult<bool>.Fail(404, "Ingestion batch not found.");
        }

        if (batch.Status is not (IngestionBatchStatus.COMMITTED or IngestionBatchStatus.PARTIAL))
        {
            return AuthResult<bool>.Fail(409, "Only committed or partial batches can be rolled back.");
        }

        var authErr = await AuthorizeAndGuardStateAsync(batch.CountryCode, batch.FiscalYear, batch.DatasetName, cancellationToken);
        if (authErr is not null)
        {
            return AuthResult<bool>.Fail(authErr.Value.Status, authErr.Value.Message);
        }

        if (!string.IsNullOrWhiteSpace(batch.RollbackSnapshotJson))
        {
            var ids = JsonSerializer.Deserialize<List<Guid>>(batch.RollbackSnapshotJson) ?? [];
            if (batch.DatasetName is DatasetNames.HrStaff or DatasetNames.Resources)
            {
                var lines = await _dbContext.ForecastResourceLines
                    .IgnoreQueryFilters()
                    .Where(r => ids.Contains(r.Id))
                    .ToListAsync(cancellationToken);
                foreach (var l in lines)
                {
                    l.IsDeleted = true;
                    l.DeletedAtUtc = DateTimeOffset.UtcNow;
                    l.DeletedBy = _currentUser.Email ?? "ROLLBACK";
                }
            }
            else if (batch.DatasetName == DatasetNames.Projects)
            {
                var projects = await _dbContext.Projects
                    .IgnoreQueryFilters()
                    .Where(p => ids.Contains(p.Id))
                    .ToListAsync(cancellationToken);
                foreach (var p in projects)
                {
                    p.IsDeleted = true;
                    p.DeletedAtUtc = DateTimeOffset.UtcNow;
                    p.DeletedBy = _currentUser.Email ?? "ROLLBACK";
                }
            }
        }

        batch.Status = IngestionBatchStatus.ROLLED_BACK;
        batch.RolledBackAtUtc = DateTimeOffset.UtcNow;
        batch.RolledBackBy = _currentUser.Email ?? "SYSTEM";
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            "IngestionBatch",
            batch.Id.ToString(),
            "INGESTION_ROLLED_BACK",
            $"Rolled back {batch.DatasetName} batch ({batch.Channel}).",
            batch.CountryCode), cancellationToken);

        return AuthResult<bool>.Ok(true);
    }

    public async Task<AuthResult<IReadOnlyList<IngestionBatchDto>>> GetBatchesAsync(
        string? countryCode,
        int? fiscalYear,
        CancellationToken cancellationToken = default)
    {
        IQueryable<IngestionBatch> q = _dbContext.IngestionBatches.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            string cc = countryCode.Trim().ToUpperInvariant();
            q = q.Where(b => b.CountryCode == cc);
        }
        if (fiscalYear.HasValue)
        {
            q = q.Where(b => b.FiscalYear == fiscalYear.Value);
        }

        var items = await q
            .OrderByDescending(b => b.InitiatedAtUtc)
            .Take(100)
            .Select(b => new IngestionBatchDto(
                b.Id, b.CountryCode, b.FiscalYear, b.DatasetName, b.Channel, b.Mode, b.Status,
                b.FileName, b.FileHashSha256, b.TotalRows, b.ValidRows, b.WarningRows, b.ErrorRows,
                b.CreatedCount, b.UpdatedCount, b.InitiatedBy, b.InitiatedAtUtc, b.CommittedAtUtc, b.RolledBackAtUtc))
            .ToListAsync(cancellationToken);

        return AuthResult<IReadOnlyList<IngestionBatchDto>>.Ok(items);
    }

    private async Task<(int Status, string Message)?> AuthorizeAndGuardStateAsync(
        string countryCode,
        int fiscalYear,
        string dataset,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.Role.HasValue)
        {
            return (401, "Unauthorized.");
        }

        UserRole role = _currentUser.Role.Value;

        // BR-01: Country-scoped roles cannot write to another country
        if (!_currentUser.IsGlobalScope &&
            !string.Equals(countryCode, _currentUser.CountryCode, StringComparison.OrdinalIgnoreCase))
        {
            return (403, $"Forbidden: cannot ingest data for country '{countryCode}'.");
        }

        // BR-07: COUNTRY_HR may only ingest HR_STAFF
        if (role == UserRole.COUNTRY_HR && dataset != DatasetNames.HrStaff)
        {
            return (403, "Country HR is restricted to HR Staff & Salaries.");
        }

        if (role == UserRole.HIGH_BOARD)
        {
            return (403, "High Board is read-only for operational datasets.");
        }

        if (dataset is DatasetNames.TaxFx or DatasetNames.QbMappings or DatasetNames.Users &&
            role != UserRole.SYSTEM_ADMIN &&
            !(dataset == DatasetNames.Users && role == UserRole.COUNTRY_MANAGER))
        {
            return (403, $"Insufficient permissions for dataset '{dataset}'.");
        }

        // BR-05 / BR-22: Reject direct writes into locked forecasts
        if (dataset is DatasetNames.Projects or DatasetNames.SalesSiteTypes or DatasetNames.HrStaff
            or DatasetNames.Resources or DatasetNames.Subco or DatasetNames.Material
            or DatasetNames.Others or DatasetNames.Misc or DatasetNames.CountryGa
            or DatasetNames.Milestones or DatasetNames.CashFlow)
        {
            AnnualForecast? forecast = await _dbContext.AnnualForecasts
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.CountryCode == countryCode && f.FiscalYear == fiscalYear, cancellationToken);

            if (forecast is not null && forecast.Status == ForecastStatus.APPROVED_LOCKED)
            {
                return (409, $"Forecast for {countryCode} {fiscalYear} is APPROVED_LOCKED. Submit a Change Request instead.");
            }
        }

        return null;
    }

    private async Task ValidateDatasetRowsAsync(
        string countryCode,
        int fiscalYear,
        string dataset,
        IReadOnlyList<Dictionary<string, string?>> rows,
        List<IngestionRowError> errors,
        CancellationToken cancellationToken)
    {
        bool countryExists = await _dbContext.Countries.AnyAsync(c => c.CountryCode == countryCode && c.IsActive, cancellationToken);
        if (!countryExists)
        {
            errors.Add(new IngestionRowError(0, "CountryCode", "ERROR", $"Unknown country '{countryCode}'."));
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            int rowNum = i + 1;
            var r = rows[i];

            switch (dataset)
            {
                case DatasetNames.Projects:
                    RequireField(r, "Code", rowNum, errors);
                    RequireField(r, "Name", rowNum, errors);
                    RequireNonNegativeDecimal(r, "OpeningAccruedRevenueLocal", rowNum, errors);
                    RequireNonNegativeDecimal(r, "OpeningAccountsReceivableLocal", rowNum, errors);
                    break;

                case DatasetNames.HrStaff:
                case DatasetNames.Resources:
                    RequireField(r, "EmployeeId", rowNum, errors);
                    RequireField(r, "FullName", rowNum, errors);
                    RequireNonNegativeDecimal(r, "NetSalaryLocal", rowNum, errors);
                    break;

                case DatasetNames.Misc:
                    RequireField(r, "ProjectCode", rowNum, errors);
                    RequireField(r, "Description", rowNum, errors);
                    string qb = GetVal(r, "QbAccountCode") ?? string.Empty;
                    if (!AllowedMiscQbCodes.Contains(qb))
                    {
                        errors.Add(new IngestionRowError(rowNum, "QbAccountCode", "WARNING", $"QB account '{qb}' is not in the 36 Blue Misc accounts; will roll into 2041 Other Expenses."));
                    }
                    break;

                case DatasetNames.Milestones:
                    RequireField(r, "ProjectCode", rowNum, errors);
                    RequireNonNegativeDecimal(r, "BillingPct", rowNum, errors);
                    break;

                case DatasetNames.TaxFx:
                    RequireNonNegativeDecimal(r, "FxRateToUsd", rowNum, errors);
                    RequireNonNegativeDecimal(r, "VatRate", rowNum, errors);
                    RequireNonNegativeDecimal(r, "WhtRate", rowNum, errors);
                    break;
            }
        }

        // BR-10: Strict Milestone 100% check per project
        if (dataset == DatasetNames.Milestones && rows.Count > 0)
        {
            foreach (var group in rows.GroupBy(r => GetVal(r, "ProjectCode") ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                decimal sum = 0m;
                foreach (var r in group)
                {
                    if (decimal.TryParse(GetVal(r, "BillingPct"), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal pct))
                    {
                        sum += pct > 1m ? pct / 100m : pct;
                    }
                }

                if (Math.Abs(sum - 1m) > 0.0001m)
                {
                    errors.Add(new IngestionRowError(1, "BillingPct", "ERROR", $"BR-10: Milestones for project '{group.Key}' sum to {sum:P2}, must equal 100%."));
                }
            }
        }
    }

    private async Task<(int Created, int Updated, int Rejected, string RollbackJson)> ApplyRowsAtomicallyAsync(
        IngestionBatch batch,
        IReadOnlyList<Dictionary<string, string?>> rows,
        CancellationToken cancellationToken)
    {
        int created = 0;
        int updated = 0;
        int rejected = 0;
        var createdIds = new List<Guid>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string actor = _currentUser.Email ?? "SYSTEM";
        string sourceRef = batch.FileName ?? batch.Id.ToString();

        var forecast = await EnsureForecastDraftAsync(batch.CountryCode, batch.FiscalYear, cancellationToken);

        if (batch.DatasetName is DatasetNames.HrStaff or DatasetNames.Resources)
        {
            if (batch.Mode == IngestionMode.REPLACE)
            {
                var existingAll = await _dbContext.ForecastResourceLines
                    .Where(r => r.ForecastId == forecast.Id)
                    .ToListAsync(cancellationToken);
                foreach (var e in existingAll)
                {
                    if (batch.DatasetName == DatasetNames.HrStaff && e.AllocationType != ResourceAllocationType.UNASSIGNED)
                    {
                        continue; // BR-08: preserve assigned project/G&A allocations
                    }
                    e.IsDeleted = true;
                    e.DeletedAtUtc = now;
                    e.DeletedBy = actor;
                }
            }

            var existingByEmp = await _dbContext.ForecastResourceLines
                .Where(r => r.ForecastId == forecast.Id)
                .ToDictionaryAsync(r => r.EmployeeId, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var r in rows)
            {
                string empId = GetVal(r, "EmployeeId") ?? string.Empty;
                if (existingByEmp.TryGetValue(empId, out var existing))
                {
                    if (HasHigherPrecedence(existing.Source, batch.Channel))
                    {
                        QueueConflict(batch, empId, "EmployeeId", existing.Source, batch.Channel);
                        rejected++;
                        continue;
                    }

                    existing.FullName = GetVal(r, "FullName") ?? existing.FullName;
                    existing.Position = GetVal(r, "Position") ?? existing.Position;
                    existing.NetSalaryLocal = ParseDecimal(r, "NetSalaryLocal", existing.NetSalaryLocal);
                    existing.SalaryTaxLocal = ParseDecimal(r, "SalaryTaxLocal", existing.SalaryTaxLocal);
                    existing.SocInsEmpLocal = ParseDecimal(r, "SocInsEmpLocal", existing.SocInsEmpLocal);
                    existing.SocInsCoLocal = ParseDecimal(r, "SocInsCoLocal", existing.SocInsCoLocal);
                    existing.Source = batch.Channel;
                    existing.SourceRef = sourceRef;
                    existing.ImportedBy = actor;
                    existing.ImportedAtUtc = now;
                    updated++;
                }
                else
                {
                    var entity = new ForecastResourceLine
                    {
                        Id = Guid.NewGuid(),
                        ForecastId = forecast.Id,
                        // BR-08: HR_STAFF always forced to UNASSIGNED
                        AllocationType = batch.DatasetName == DatasetNames.HrStaff
                            ? ResourceAllocationType.UNASSIGNED
                            : Enum.TryParse<ResourceAllocationType>(GetVal(r, "AllocationType"), true, out var at) ? at : ResourceAllocationType.UNASSIGNED,
                        EmployeeId = empId,
                        FullName = GetVal(r, "FullName") ?? empId,
                        Position = GetVal(r, "Position") ?? string.Empty,
                        StartMonth = (int)ParseDecimal(r, "StartMonth", 0m),
                        EndMonth = (int)ParseDecimal(r, "EndMonth", 11m),
                        NetSalaryLocal = ParseDecimal(r, "NetSalaryLocal", 0m),
                        SalaryTaxLocal = ParseDecimal(r, "SalaryTaxLocal", 0m),
                        SocInsEmpLocal = ParseDecimal(r, "SocInsEmpLocal", 0m),
                        SocInsCoLocal = ParseDecimal(r, "SocInsCoLocal", 0m),
                        TrainingAmountLocal = ParseDecimal(r, "TrainingAmountLocal", 0m),
                        TrainingMonth = (int)ParseDecimal(r, "TrainingMonth", 0m),
                        CoursesAmountLocal = ParseDecimal(r, "CoursesAmountLocal", 0m),
                        CoursesMonth = (int)ParseDecimal(r, "CoursesMonth", 0m),
                        Source = batch.Channel,
                        SourceRef = sourceRef,
                        ImportedBy = actor,
                        ImportedAtUtc = now
                    };
                    _dbContext.ForecastResourceLines.Add(entity);
                    existingByEmp[empId] = entity;
                    createdIds.Add(entity.Id);
                    created++;
                }
            }
        }
        else if (batch.DatasetName == DatasetNames.Projects)
        {
            var existingByCode = await _dbContext.Projects
                .Where(p => p.CountryCode == batch.CountryCode)
                .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var r in rows)
            {
                string code = GetVal(r, "Code") ?? string.Empty;
                if (existingByCode.TryGetValue(code, out var existing))
                {
                    if (HasHigherPrecedence(existing.Source, batch.Channel))
                    {
                        QueueConflict(batch, code, "ProjectCode", existing.Source, batch.Channel);
                        rejected++;
                        continue;
                    }

                    existing.Name = GetVal(r, "Name") ?? existing.Name;
                    existing.Customer = GetVal(r, "Customer") ?? existing.Customer;
                    existing.Sector = GetVal(r, "Sector") ?? existing.Sector;
                    existing.QbCostCenter = GetVal(r, "QbCostCenter") ?? existing.QbCostCenter;
                    existing.OpeningAccruedRevenueLocal = ParseDecimal(r, "OpeningAccruedRevenueLocal", existing.OpeningAccruedRevenueLocal);
                    existing.OpeningAccountsReceivableLocal = ParseDecimal(r, "OpeningAccountsReceivableLocal", existing.OpeningAccountsReceivableLocal);
                    existing.Source = batch.Channel;
                    existing.SourceRef = sourceRef;
                    existing.ImportedBy = actor;
                    existing.ImportedAtUtc = now;
                    updated++;
                }
                else
                {
                    var proj = new Project
                    {
                        Id = Guid.NewGuid(),
                        Code = code,
                        CountryCode = batch.CountryCode,
                        Customer = GetVal(r, "Customer") ?? "Customer",
                        Name = GetVal(r, "Name") ?? code,
                        Sector = GetVal(r, "Sector") ?? "TE",
                        QbCostCenter = GetVal(r, "QbCostCenter") ?? code,
                        PaymentTermsValue = ParseDecimal(r, "PaymentTermsValue", 1m),
                        PaymentTermsUnit = Enum.TryParse<DurationUnit>(GetVal(r, "PaymentTermsUnit"), true, out var du) ? du : DurationUnit.MONTHS,
                        OpeningAccruedRevenueLocal = ParseDecimal(r, "OpeningAccruedRevenueLocal", 0m),
                        OpeningAccountsReceivableLocal = ParseDecimal(r, "OpeningAccountsReceivableLocal", 0m),
                        Source = batch.Channel,
                        SourceRef = sourceRef,
                        ImportedBy = actor,
                        ImportedAtUtc = now
                    };
                    _dbContext.Projects.Add(proj);
                    existingByCode[code] = proj;
                    createdIds.Add(proj.Id);
                    created++;
                }
            }
        }
        else if (batch.DatasetName == DatasetNames.Misc)
        {
            var projectMap = await _dbContext.Projects
                .Where(p => p.CountryCode == batch.CountryCode)
                .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var r in rows)
            {
                string projCode = GetVal(r, "ProjectCode") ?? string.Empty;
                if (!projectMap.TryGetValue(projCode, out var proj))
                {
                    rejected++;
                    continue;
                }

                var pl = await _dbContext.ForecastProjectLines
                    .FirstOrDefaultAsync(l => l.ForecastId == forecast.Id && l.ProjectId == proj.Id, cancellationToken);
                if (pl is null)
                {
                    pl = new ForecastProjectLine { Id = Guid.NewGuid(), ForecastId = forecast.Id, ProjectId = proj.Id };
                    _dbContext.ForecastProjectLines.Add(pl);
                }

                string qb = GetVal(r, "QbAccountCode") ?? "2041";
                if (!AllowedMiscQbCodes.Contains(qb)) qb = "2041";

                var misc = new ForecastMiscLine
                {
                    Id = Guid.NewGuid(),
                    ForecastProjectLineId = pl.Id,
                    Description = GetVal(r, "Description") ?? "Misc Expense",
                    QbAccountCode = qb,
                    M01 = ParseDecimal(r, "M01", 0m), M02 = ParseDecimal(r, "M02", 0m), M03 = ParseDecimal(r, "M03", 0m),
                    M04 = ParseDecimal(r, "M04", 0m), M05 = ParseDecimal(r, "M05", 0m), M06 = ParseDecimal(r, "M06", 0m),
                    M07 = ParseDecimal(r, "M07", 0m), M08 = ParseDecimal(r, "M08", 0m), M09 = ParseDecimal(r, "M09", 0m),
                    M10 = ParseDecimal(r, "M10", 0m), M11 = ParseDecimal(r, "M11", 0m), M12 = ParseDecimal(r, "M12", 0m),
                    Source = batch.Channel,
                    SourceRef = sourceRef,
                    ImportedBy = actor,
                    ImportedAtUtc = now
                };
                _dbContext.ForecastMiscLines.Add(misc);
                created++;
            }
        }
        else if (batch.DatasetName == DatasetNames.CountryGa)
        {
            foreach (var r in rows)
            {
                _dbContext.ForecastGaLines.Add(new ForecastGaLine
                {
                    Id = Guid.NewGuid(),
                    ForecastId = forecast.Id,
                    Department = GetVal(r, "Department") ?? "General",
                    Category = GetVal(r, "Category") ?? "General",
                    QbAccountCode = GetVal(r, "QbAccountCode") ?? "2041",
                    M01 = ParseDecimal(r, "M01", 0m), M02 = ParseDecimal(r, "M02", 0m), M03 = ParseDecimal(r, "M03", 0m),
                    M04 = ParseDecimal(r, "M04", 0m), M05 = ParseDecimal(r, "M05", 0m), M06 = ParseDecimal(r, "M06", 0m),
                    M07 = ParseDecimal(r, "M07", 0m), M08 = ParseDecimal(r, "M08", 0m), M09 = ParseDecimal(r, "M09", 0m),
                    M10 = ParseDecimal(r, "M10", 0m), M11 = ParseDecimal(r, "M11", 0m), M12 = ParseDecimal(r, "M12", 0m),
                    Source = batch.Channel,
                    SourceRef = sourceRef,
                    ImportedBy = actor,
                    ImportedAtUtc = now
                });
                created++;
            }
        }
        else if (batch.DatasetName == DatasetNames.TaxFx)
        {
            foreach (var r in rows)
            {
                int fy = (int)ParseDecimal(r, "FiscalYear", batch.FiscalYear);
                var existing = await _dbContext.CountryTaxFxRates
                    .FirstOrDefaultAsync(t => t.CountryCode == batch.CountryCode && t.FiscalYear == fy, cancellationToken);
                if (existing is not null)
                {
                    existing.FxRateToUsd = ParseDecimal(r, "FxRateToUsd", existing.FxRateToUsd);
                    existing.VatRate = ParseDecimal(r, "VatRate", existing.VatRate);
                    existing.WhtRate = ParseDecimal(r, "WhtRate", existing.WhtRate);
                    existing.UpdatedAtUtc = now;
                    existing.Source = batch.Channel;
                    existing.SourceRef = sourceRef;
                    existing.ImportedBy = actor;
                    existing.ImportedAtUtc = now;
                    updated++;
                }
                else
                {
                    _dbContext.CountryTaxFxRates.Add(new CountryTaxFxRate
                    {
                        Id = Guid.NewGuid(),
                        CountryCode = batch.CountryCode,
                        FiscalYear = fy,
                        FxRateToUsd = ParseDecimal(r, "FxRateToUsd", 1m),
                        VatRate = ParseDecimal(r, "VatRate", 0.18m),
                        WhtRate = ParseDecimal(r, "WhtRate", 0.03m),
                        UpdatedAtUtc = now,
                        Source = batch.Channel,
                        SourceRef = sourceRef,
                        ImportedBy = actor,
                        ImportedAtUtc = now
                    });
                    created++;
                }
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (created, updated, rejected, JsonSerializer.Serialize(createdIds));
    }

    private async Task<AnnualForecast> EnsureForecastDraftAsync(string countryCode, int fiscalYear, CancellationToken cancellationToken)
    {
        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.CountryCode == countryCode && f.FiscalYear == fiscalYear, cancellationToken);

        if (forecast is null)
        {
            forecast = new AnnualForecast
            {
                Id = Guid.NewGuid(),
                CountryCode = countryCode,
                FiscalYear = fiscalYear,
                Version = 1,
                Status = ForecastStatus.DRAFT,
                AssignedPreparerRole = UserRole.COUNTRY_MANAGER,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            _dbContext.AnnualForecasts.Add(forecast);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return forecast;
    }

    private static bool HasHigherPrecedence(DataSourceChannel existing, DataSourceChannel incoming) =>
        DefaultPrecedence[existing] > DefaultPrecedence[incoming];

    private void QueueConflict(
        IngestionBatch batch,
        string naturalKey,
        string field,
        DataSourceChannel existing,
        DataSourceChannel incoming)
    {
        _dbContext.ReconciliationExceptions.Add(new ReconciliationException
        {
            Id = Guid.NewGuid(),
            IngestionBatchId = batch.Id,
            CountryCode = batch.CountryCode,
            SourceType = ExceptionSourceType.INGESTION_CONFLICT,
            Severity = ExceptionSeverity.WARNING,
            Status = ExceptionStatus.OPEN,
            ProjectCode = naturalKey,
            Description = $"Conflict on {batch.DatasetName} ({field}={naturalKey}): existing {existing} row has higher precedence than incoming {incoming}.",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }

    private static Dictionary<string, string?> SanitizeRow(Dictionary<string, string?> row)
    {
        var clean = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in row)
        {
            clean[kv.Key.Trim()] = kv.Value is null ? null : ExcelTemplateService.SanitizeCellValue(kv.Value);
        }
        return clean;
    }

    private static string? GetVal(Dictionary<string, string?> row, string key) =>
        row.TryGetValue(key, out string? v) ? v?.Trim() : null;

    private static decimal ParseDecimal(Dictionary<string, string?> row, string key, decimal fallback) =>
        decimal.TryParse(GetVal(row, key), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d) ? d : fallback;

    private static void RequireField(Dictionary<string, string?> row, string key, int rowNum, List<IngestionRowError> errors)
    {
        if (string.IsNullOrWhiteSpace(GetVal(row, key)))
        {
            errors.Add(new IngestionRowError(rowNum, key, "ERROR", $"Missing required field '{key}'."));
        }
    }

    private static void RequireNonNegativeDecimal(Dictionary<string, string?> row, string key, int rowNum, List<IngestionRowError> errors)
    {
        string? raw = GetVal(row, key);
        if (string.IsNullOrWhiteSpace(raw)) return;
        if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d) || d < 0m)
        {
            errors.Add(new IngestionRowError(rowNum, key, "ERROR", $"Field '{key}' must be a non-negative number."));
        }
    }

    private sealed record StoredBatchPayload(
        List<Dictionary<string, string?>> Rows,
        List<IngestionRowError> Errors);
}
