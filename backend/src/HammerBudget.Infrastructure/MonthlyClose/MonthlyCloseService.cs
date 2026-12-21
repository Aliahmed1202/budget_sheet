using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Application.Finance;
using HammerBudget.Application.Forecasts;
using HammerBudget.Application.MonthlyClose;
using HammerBudget.Domain.Entities;
using HammerBudget.Domain.Enums;
using HammerBudget.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MonthlyCloseEntity = HammerBudget.Domain.Entities.MonthlyClose;

namespace HammerBudget.Infrastructure.MonthlyClose;

public sealed class MonthlyCloseService : IMonthlyCloseService
{
    private readonly AppDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceEngine _financeEngine;
    private readonly IAuditService _audit;

    public MonthlyCloseService(
        AppDbContext dbContext,
        ICurrentUserService currentUser,
        IFinanceEngine financeEngine,
        IAuditService audit)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _financeEngine = financeEngine;
        _audit = audit;
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> GetWorkspaceAsync(
        string countryCode,
        int fiscalYear,
        int monthIndex,
        CancellationToken cancellationToken = default)
    {
        if (monthIndex < 1 || monthIndex > 12)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "MonthIndex must be between 1 and 12.");
        }

        string cc = countryCode.Trim().ToUpperInvariant();
        if (!IsCountryAllowed(cc))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, $"Forbidden: cannot access Monthly Close for '{cc}'.");
        }

        if (_currentUser.Role == UserRole.COUNTRY_HR)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Country HR does not have access to Monthly Close.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphAsync(cc, fiscalYear, monthIndex, cancellationToken);
        if (close is null)
        {
            Country? country = await _dbContext.Countries
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CountryCode == cc && c.IsActive, cancellationToken);
            if (country is null)
            {
                return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, $"Country '{cc}' not found.");
            }

            close = new MonthlyCloseEntity
            {
                Id = Guid.NewGuid(),
                CountryCode = cc,
                FiscalYear = fiscalYear,
                MonthIndex = monthIndex,
                Status = MonthlyCloseStatus.OPEN
            };
            _dbContext.MonthlyCloses.Add(close);
            await _dbContext.SaveChangesAsync(cancellationToken);
            close.Country = country;
        }

        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(close, cancellationToken));
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> SaveActualsAsync(
        Guid monthlyCloseId,
        SaveActualsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Only Country Finance can edit Monthly Close actuals.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, $"Forbidden: cannot modify Monthly Close for '{close.CountryCode}'.");
        }

        if (close.Status is not (MonthlyCloseStatus.OPEN or MonthlyCloseStatus.RETURNED))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, $"Cannot modify actuals while Monthly Close is {close.Status}.");
        }

        foreach (UpsertActualsRecordInput item in request.Actuals)
        {
            if (string.IsNullOrWhiteSpace(item.QbAccountCode))
            {
                return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "QbAccountCode is required for every actuals line.");
            }
        }

        if (close.ActualsRecords.Count > 0)
        {
            _dbContext.ActualsRecords.RemoveRange(close.ActualsRecords);
            close.ActualsRecords.Clear();
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (UpsertActualsRecordInput item in request.Actuals)
        {
            ActualsRecord entity = new()
            {
                Id = Guid.NewGuid(),
                MonthlyCloseId = close.Id,
                ProjectId = item.ProjectId,
                SourceSystem = item.SourceSystem,
                QbAccountCode = item.QbAccountCode.Trim(),
                MetricCategory = item.MetricCategory,
                AmountLocal = item.AmountLocal,
                ExternalReference = string.IsNullOrWhiteSpace(item.ExternalReference) ? null : item.ExternalReference.Trim(),
                Source = DataSourceChannel.MANUAL,
                ImportedBy = _currentUser.Email,
                ImportedAtUtc = now
            };
            close.ActualsRecords.Add(entity);
            _dbContext.ActualsRecords.Add(entity);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "MonthlyClose",
            EntityId: close.Id.ToString(),
            Action: "MONTHLY_ACTUALS_SAVED",
            Details: $"Saved {close.ActualsRecords.Count} actuals lines for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}",
            CountryCode: close.CountryCode), cancellationToken);

        MonthlyCloseEntity refreshed = (await LoadCloseGraphByIdAsync(close.Id, cancellationToken))!;
        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(refreshed, cancellationToken));
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> ImportQuickBooksPnlAsync(
        Guid monthlyCloseId,
        Stream fileStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Only Country Finance can import Monthly Close actuals.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, $"Forbidden: cannot modify Monthly Close for '{close.CountryCode}'.");
        }

        if (close.Status is not (MonthlyCloseStatus.OPEN or MonthlyCloseStatus.RETURNED))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, $"Cannot import actuals while Monthly Close is {close.Status}.");
        }

        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms, cancellationToken);
        ms.Position = 0;

        using var workbook = new XLWorkbook(ms);
        IXLWorksheet? ws = workbook.Worksheets.FirstOrDefault(w =>
            string.Equals(w.Name.Trim(), "Profit and Loss", StringComparison.OrdinalIgnoreCase))
            ?? workbook.Worksheets.FirstOrDefault();

        if (ws is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "Excel workbook contains no worksheets.");
        }

        static string NormalizeHeader(string? s) =>
            string.Join(' ', (s ?? string.Empty).Replace('\u00A0', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));

        int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        int lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        int headerRow = -1;
        int totalCol = -1;

        for (int r = 1; r <= Math.Min(15, lastRow); r++)
        {
            int nonEmptyCount = 0;
            int foundTotalCol = -1;
            for (int c = 2; c <= lastCol; c++)
            {
                string val = NormalizeHeader(ws.Cell(r, c).GetString());
                if (!string.IsNullOrEmpty(val))
                {
                    nonEmptyCount++;
                    if (string.Equals(val, "TOTAL", StringComparison.OrdinalIgnoreCase))
                    {
                        foundTotalCol = c;
                    }
                }
            }
            if (foundTotalCol > 2 && nonEmptyCount >= 2)
            {
                headerRow = r;
                totalCol = foundTotalCol;
                break;
            }
        }

        if (headerRow < 0)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "Could not locate QuickBooks class header row with TOTAL column.");
        }

        List<Project> projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.CountryCode == close.CountryCode && !p.IsDeleted)
            .ToListAsync(cancellationToken);

        Dictionary<string, QbAccountCategory> qbCategories = await _dbContext.QbAccounts
            .AsNoTracking()
            .ToDictionaryAsync(a => a.Code.Trim(), a => a.Category, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Map column index -> ProjectId (null = Company / G&A)
        var colProjectMap = new Dictionary<int, Guid?>();
        for (int c = 2; c < totalCol; c++)
        {
            string hdr = NormalizeHeader(ws.Cell(headerRow, c).GetString());
            if (string.IsNullOrEmpty(hdr)) continue;

            Match numMatch = Regex.Match(hdr, @"^(\d+)\b");
            string prefix = numMatch.Success ? numMatch.Groups[1].Value : string.Empty;

            if (prefix == "400"
                || hdr.Contains("management", StringComparison.OrdinalIgnoreCase)
                || hdr.Contains("managment", StringComparison.OrdinalIgnoreCase)
                || hdr.Contains("g&a", StringComparison.OrdinalIgnoreCase))
            {
                colProjectMap[c] = null;
                continue;
            }

            Match codeBracket = Regex.Match(hdr, @"\[([^\]]+)\]\s*$");
            Project? matched = codeBracket.Success
                ? projects.FirstOrDefault(p =>
                    string.Equals(p.Code.Trim(), codeBracket.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase))
                : null;

            matched ??= projects.FirstOrDefault(p =>
                string.Equals(NormalizeHeader(p.QbCostCenter), hdr, StringComparison.OrdinalIgnoreCase));

            if (matched is null && !string.IsNullOrEmpty(prefix))
            {
                matched = projects.FirstOrDefault(p =>
                {
                    string cc = NormalizeHeader(p.QbCostCenter);
                    return string.Equals(cc, prefix, StringComparison.OrdinalIgnoreCase)
                        || cc.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase);
                });
            }

            if (matched is not null)
            {
                colProjectMap[c] = matched.Id;
            }
        }

        if (colProjectMap.Count == 0)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "No QuickBooks class columns matched any project or Company / G&A.");
        }

        static bool TryReadCellDecimal(IXLCell cell, out decimal value)
        {
            if (cell.TryGetValue(out decimal d))
            {
                value = d;
                return true;
            }
            string raw = cell.GetString().Replace(",", string.Empty).Trim();
            return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        if (close.ActualsRecords.Count > 0)
        {
            _dbContext.ActualsRecords.RemoveRange(close.ActualsRecords);
            close.ActualsRecords.Clear();
        }

        string section = string.Empty;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        int importedCount = 0;

        for (int r = headerRow + 1; r <= lastRow; r++)
        {
            string rawLabel = ws.Cell(r, 1).GetString().Replace('\u00A0', ' ');
            string label = rawLabel.Trim();
            if (string.IsNullOrEmpty(label)) continue;

            if (string.Equals(label, "Income", StringComparison.OrdinalIgnoreCase)) { section = "INCOME"; continue; }
            if (string.Equals(label, "Cost of Sales", StringComparison.OrdinalIgnoreCase)) { section = "COGS"; continue; }
            if (string.Equals(label, "Expenses", StringComparison.OrdinalIgnoreCase)) { section = "GA"; continue; }
            if (string.Equals(label, "Other Expenses", StringComparison.OrdinalIgnoreCase)) { section = "OTHER"; continue; }

            if (label.StartsWith("Total ", StringComparison.OrdinalIgnoreCase)
                || string.Equals(label, "Gross Profit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(label, "Net Operating Income", StringComparison.OrdinalIgnoreCase)
                || string.Equals(label, "Net Other Income", StringComparison.OrdinalIgnoreCase)
                || string.Equals(label, "Net Income", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Match qbMatch = Regex.Match(label, @"^(\d{3,6})\b");
            if (!qbMatch.Success || string.IsNullOrEmpty(section)) continue;
            string qbCode = qbMatch.Groups[1].Value;

            foreach (var (colIdx, projectId) in colProjectMap)
            {
                if (!TryReadCellDecimal(ws.Cell(r, colIdx), out decimal amt) || amt == 0m) continue;

                FinancialMetricCategory metricCat = section switch
                {
                    "INCOME" => FinancialMetricCategory.SALES,
                    "OTHER" => FinancialMetricCategory.OTHER_OPEX,
                    "GA" => FinancialMetricCategory.GA,
                    "COGS" when projectId is null => FinancialMetricCategory.GA,
                    "COGS" => qbCategories.TryGetValue(qbCode, out QbAccountCategory qbCat)
                        ? qbCat switch
                        {
                            QbAccountCategory.RESOURCES => FinancialMetricCategory.COGS_RESOURCES,
                            QbAccountCategory.SUBCO => FinancialMetricCategory.COGS_SUBCO,
                            QbAccountCategory.MATERIAL => FinancialMetricCategory.COGS_MATERIALS,
                            QbAccountCategory.MISC => FinancialMetricCategory.COGS_MISC,
                            _ => FinancialMetricCategory.COGS_OTHER
                        }
                        : FinancialMetricCategory.COGS_OTHER,
                    _ => FinancialMetricCategory.COGS_OTHER
                };

                ActualsRecord entity = new()
                {
                    Id = Guid.NewGuid(),
                    MonthlyCloseId = close.Id,
                    ProjectId = projectId,
                    SourceSystem = ActualsSourceSystem.QUICKBOOKS,
                    QbAccountCode = qbCode,
                    MetricCategory = metricCat,
                    AmountLocal = Math.Round(amt, 2),
                    ExternalReference = fileName.Length > 120 ? fileName[..120] : fileName,
                    Source = DataSourceChannel.EXCEL,
                    ImportedBy = _currentUser.Email,
                    ImportedAtUtc = now
                };
                close.ActualsRecords.Add(entity);
                _dbContext.ActualsRecords.Add(entity);
                importedCount++;
            }
        }

        close.LastQbSyncAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "MonthlyClose",
            EntityId: close.Id.ToString(),
            Action: "MONTHLY_ACTUALS_QB_PNL_IMPORTED",
            Details: $"Imported {importedCount} QB P&L actuals lines from '{fileName}' for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}",
            CountryCode: close.CountryCode), cancellationToken);

        MonthlyCloseEntity refreshed = (await LoadCloseGraphByIdAsync(close.Id, cancellationToken))!;
        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(refreshed, cancellationToken));
    }

    public async Task<AuthResult<(byte[] Bytes, string FileName)>> ExportActualsTemplateAsync(
        Guid monthlyCloseId,
        CancellationToken cancellationToken = default)
    {
        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<(byte[] Bytes, string FileName)>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<(byte[] Bytes, string FileName)>.Fail(403, $"Forbidden: cannot export template for '{close.CountryCode}'.");
        }

        Country? country = await _dbContext.Countries
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CountryCode == close.CountryCode, cancellationToken);

        List<Project> projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.CountryCode == close.CountryCode && !p.IsDeleted)
            .ToListAsync(cancellationToken);
        projects = projects.OrderBy(p => p.Code, NaturalStringComparer.Instance).ToList();

        List<QbAccount> qbAccounts = await _dbContext.QbAccounts
            .AsNoTracking()
            .Where(q => q.IsActive)
            .OrderBy(q => q.SortOrder)
            .ToListAsync(cancellationToken);

        List<ForecastGaLine> gaLines = await _dbContext.ForecastGaLines
            .AsNoTracking()
            .Include(g => g.Forecast)
            .Where(g => !g.IsDeleted
                && g.Forecast != null
                && g.Forecast.CountryCode == close.CountryCode
                && g.Forecast.FiscalYear == close.FiscalYear)
            .ToListAsync(cancellationToken);

        var dupCostCenters = projects
            .GroupBy(p => (p.QbCostCenter ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrEmpty(g.Key) && g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        using var workbook = new XLWorkbook();
        IXLWorksheet ws = workbook.Worksheets.Add("Profit and Loss");

        string countryTitle = (country?.Name ?? close.CountryCode).ToUpperInvariant();
        string monthName = new DateTime(close.FiscalYear, Math.Clamp(close.MonthIndex, 1, 12), 1)
            .ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        ws.Cell(1, 1).Value = $"HAMMER {countryTitle}";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;
        ws.Cell(2, 1).Value = "Profit and Loss";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(3, 1).Value = monthName;
        ws.Cell(3, 1).Style.Font.Italic = true;

        int col = 2;
        foreach (Project p in projects)
        {
            string cc = string.IsNullOrWhiteSpace(p.QbCostCenter) ? $"{p.Code} {p.Name}" : p.QbCostCenter.Trim();
            string header = dupCostCenters.Contains(cc) ? $"{cc} [{p.Code}]" : cc;
            ws.Cell(5, col).Value = header;
            ws.Cell(5, col).Style.Font.Bold = true;
            ws.Cell(5, col).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2FF");
            ws.Cell(5, col).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            col++;
        }

        int gaCol = col++;
        ws.Cell(5, gaCol).Value = "400 Management";
        ws.Cell(5, gaCol).Style.Font.Bold = true;
        ws.Cell(5, gaCol).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
        ws.Cell(5, gaCol).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        int totalCol = col;
        ws.Cell(5, totalCol).Value = "TOTAL";
        ws.Cell(5, totalCol).Style.Font.Bold = true;
        ws.Cell(5, totalCol).Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
        ws.Cell(5, totalCol).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

        string firstDataColLetter = ws.Column(2).ColumnLetter();
        string lastDataColLetter = ws.Column(gaCol).ColumnLetter();

        int row = 6;
        void WriteSectionHeader(string title)
        {
            ws.Cell(row, 1).Value = title;
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
            row++;
        }

        void WriteAccountRow(string label)
        {
            ws.Cell(row, 1).Value = label;
            ws.Cell(row, totalCol).FormulaA1 = $"=SUM({firstDataColLetter}{row}:{lastDataColLetter}{row})";
            ws.Cell(row, totalCol).Style.Font.Bold = true;
            ws.Range(row, 2, row, totalCol).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        WriteSectionHeader("Income");
        WriteAccountRow("   1001 Sales Revenue");
        WriteAccountRow("   1003 OTHER INCOME");

        WriteSectionHeader("Cost of Sales");
        foreach (QbAccount qb in qbAccounts)
        {
            WriteAccountRow($"      {qb.Code} {qb.Name}");
        }

        WriteSectionHeader("Expenses");
        var distinctGa = gaLines
            .Where(g => !string.IsNullOrWhiteSpace(g.QbAccountCode) && g.QbAccountCode.Trim().All(char.IsDigit))
            .GroupBy(g => g.QbAccountCode.Trim())
            .Select(g => (Code: g.Key, Name: g.First().Category))
            .OrderBy(x => x.Code, NaturalStringComparer.Instance)
            .ToList();

        if (distinctGa.Count == 0)
        {
            distinctGa =
            [
                ("30152", "Financial audit expenses"),
                ("30192", "Medical insurance Expenses"),
                ("30291", "Office rent expenses"),
                ("3030", "Salaries Expenses"),
            ];
        }

        foreach (var (code, name) in distinctGa)
        {
            WriteAccountRow($"      {code} {name}");
        }

        WriteSectionHeader("Other Expenses");
        WriteAccountRow("   2040 Depreciation Expenses");
        WriteAccountRow("   77000 Exchange Gain or Loss");
        WriteAccountRow("   9001 Bank Interest");

        ws.SheetView.Freeze(5, 1);
        ws.Column(1).Width = 40;
        for (int c = 2; c <= totalCol; c++)
        {
            ws.Column(c).Width = 22;
        }

        using var outMs = new MemoryStream();
        workbook.SaveAs(outMs);
        string fileName = $"Hammer_{close.CountryCode}_Actuals_Template_{close.FiscalYear}_{close.MonthIndex:00}.xlsx";
        return AuthResult<(byte[] Bytes, string FileName)>.Ok((outMs.ToArray(), fileName));
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> RunReconciliationAsync(
        Guid monthlyCloseId,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Only Country Finance can run reconciliation.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, $"Forbidden: cannot reconcile '{close.CountryCode}'.");
        }

        if (close.Status is not (MonthlyCloseStatus.OPEN or MonthlyCloseStatus.RETURNED))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, $"Cannot run reconciliation while Monthly Close is {close.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        close.LastErpSyncAtUtc = now;
        close.LastQbSyncAtUtc = now;

        // Clear prior open auto-generated ERP/QB or validation exceptions for this close
        List<ReconciliationException> priorOpen = close.ReconciliationExceptions
            .Where(e => e.Status == ExceptionStatus.OPEN &&
                        (e.SourceType == ExceptionSourceType.ERP_QB_MISMATCH || e.SourceType == ExceptionSourceType.VALIDATION_ERROR))
            .ToList();
        if (priorOpen.Count > 0)
        {
            _dbContext.ReconciliationExceptions.RemoveRange(priorOpen);
            foreach (ReconciliationException p in priorOpen)
            {
                close.ReconciliationExceptions.Remove(p);
            }
        }

        // 1. Check ERP vs QuickBooks mismatch per FinancialMetricCategory
        foreach (FinancialMetricCategory category in Enum.GetValues<FinancialMetricCategory>())
        {
            List<ActualsRecord> erpRows = close.ActualsRecords
                .Where(a => a.MetricCategory == category && a.SourceSystem == ActualsSourceSystem.ERP)
                .ToList();
            List<ActualsRecord> qbRows = close.ActualsRecords
                .Where(a => a.MetricCategory == category && a.SourceSystem == ActualsSourceSystem.QUICKBOOKS)
                .ToList();

            if (erpRows.Count > 0 && qbRows.Count > 0)
            {
                decimal erpSum = erpRows.Sum(r => r.AmountLocal);
                decimal qbSum = qbRows.Sum(r => r.AmountLocal);
                if (Math.Abs(erpSum - qbSum) > 0.01m)
                {
                    ReconciliationException ex = new()
                    {
                        Id = Guid.NewGuid(),
                        MonthlyCloseId = close.Id,
                        CountryCode = close.CountryCode,
                        SourceType = ExceptionSourceType.ERP_QB_MISMATCH,
                        Severity = ExceptionSeverity.ERROR,
                        Status = ExceptionStatus.OPEN,
                        Description = $"ERP vs QuickBooks mismatch for {category}: ERP={erpSum:N2}, QB={qbSum:N2}.",
                        SourceValue = erpSum,
                        TargetValue = qbSum,
                        CreatedAtUtc = now
                    };
                    close.ReconciliationExceptions.Add(ex);
                    _dbContext.ReconciliationExceptions.Add(ex);
                }
            }
        }

        // 2. Validate QB account codes against catalog
        HashSet<string> validQbCodes = (await _dbContext.QbAccounts
            .AsNoTracking()
            .Select(q => q.Code)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (ActualsRecord row in close.ActualsRecords)
        {
            if (!validQbCodes.Contains(row.QbAccountCode))
            {
                ReconciliationException ex = new()
                {
                    Id = Guid.NewGuid(),
                    MonthlyCloseId = close.Id,
                    CountryCode = close.CountryCode,
                    SourceType = ExceptionSourceType.VALIDATION_ERROR,
                    Severity = ExceptionSeverity.ERROR,
                    Status = ExceptionStatus.OPEN,
                    ProjectCode = row.Project?.Code,
                    QbAccountCode = row.QbAccountCode,
                    Description = $"Unknown QuickBooks account code '{row.QbAccountCode}' on {row.MetricCategory}.",
                    SourceValue = row.AmountLocal,
                    CreatedAtUtc = now
                };
                close.ReconciliationExceptions.Add(ex);
                _dbContext.ReconciliationExceptions.Add(ex);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "MonthlyClose",
            EntityId: close.Id.ToString(),
            Action: "MONTHLY_RECONCILIATION_RUN",
            Details: $"Reconciliation complete for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}: {close.ReconciliationExceptions.Count(e => e.Status == ExceptionStatus.OPEN)} open exceptions",
            CountryCode: close.CountryCode), cancellationToken);

        MonthlyCloseEntity refreshed = (await LoadCloseGraphByIdAsync(close.Id, cancellationToken))!;
        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(refreshed, cancellationToken));
    }

    public async Task<AuthResult<ReconciliationExceptionDto>> ResolveExceptionAsync(
        Guid exceptionId,
        ResolveExceptionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role is not (UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_MANAGER or UserRole.HIGH_BOARD))
        {
            return AuthResult<ReconciliationExceptionDto>.Fail(403, "Forbidden: role cannot resolve reconciliation exceptions.");
        }

        ReconciliationException? ex = await _dbContext.ReconciliationExceptions
            .FirstOrDefaultAsync(e => e.Id == exceptionId, cancellationToken);

        if (ex is null)
        {
            return AuthResult<ReconciliationExceptionDto>.Fail(404, "Reconciliation exception not found.");
        }

        if (!IsCountryAllowed(ex.CountryCode))
        {
            return AuthResult<ReconciliationExceptionDto>.Fail(403, $"Forbidden: cannot resolve exception for '{ex.CountryCode}'.");
        }

        if (string.IsNullOrWhiteSpace(request.ResolutionNote))
        {
            return AuthResult<ReconciliationExceptionDto>.Fail(422, "A resolution note is required.");
        }

        if (request.Status == ExceptionStatus.OPEN)
        {
            return AuthResult<ReconciliationExceptionDto>.Fail(422, "Resolution status must be RESOLVED or REJECTED.");
        }

        ex.Status = request.Status;
        ex.ResolutionNote = request.ResolutionNote.Trim();
        ex.ResolvedBy = _currentUser.Email ?? "system";
        ex.ResolvedAtUtc = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "ReconciliationException",
            EntityId: ex.Id.ToString(),
            Action: "RECONCILIATION_EXCEPTION_RESOLVED",
            Details: $"{ex.Status}: {ex.ResolutionNote}",
            CountryCode: ex.CountryCode), cancellationToken);

        return AuthResult<ReconciliationExceptionDto>.Ok(MapExceptionDto(ex));
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> SubmitCloseAsync(
        Guid monthlyCloseId,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Only Country Finance can submit Monthly Close.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, $"Forbidden: cannot submit Monthly Close for '{close.CountryCode}'.");
        }

        if (close.Status is not (MonthlyCloseStatus.OPEN or MonthlyCloseStatus.RETURNED))
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, $"Monthly Close is {close.Status} and cannot be submitted.");
        }

        // BR-21: Monthly Close Reconciliation Gate
        int openErrors = close.ReconciliationExceptions.Count(e =>
            e.Status == ExceptionStatus.OPEN && e.Severity == ExceptionSeverity.ERROR);
        if (openErrors > 0)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(
                422,
                $"Cannot submit Monthly Close while {openErrors} open ERROR reconciliation exception(s) exist (BR-21).");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        close.Status = MonthlyCloseStatus.SUBMITTED;
        close.SubmittedBy = _currentUser.Email ?? "system";
        close.SubmittedAtUtc = now;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.HIGH_BOARD,
            CountryCode = close.CountryCode,
            Severity = NotificationSeverity.INFO,
            Title = "Monthly Close Submitted",
            Message = $"{_currentUser.FullName} submitted Monthly Close for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}.",
            LinkUrl = "/board",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "MonthlyClose",
            EntityId: close.Id.ToString(),
            Action: "MONTHLY_CLOSE_SUBMITTED",
            Details: $"Submitted Monthly Close for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}",
            CountryCode: close.CountryCode), cancellationToken);

        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(close, cancellationToken));
    }

    public async Task<AuthResult<MonthlyCloseWorkspaceDto>> ReviewCloseAsync(
        Guid monthlyCloseId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.HIGH_BOARD)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(403, "Only High Board can approve or return Monthly Close.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(404, "Monthly Close not found.");
        }

        if (close.Status != MonthlyCloseStatus.SUBMITTED)
        {
            return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, $"Monthly Close must be SUBMITTED before review (currently {close.Status}).");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!request.Approve)
        {
            if (string.IsNullOrWhiteSpace(request.Comments))
            {
                return AuthResult<MonthlyCloseWorkspaceDto>.Fail(422, "Comments are required when returning a Monthly Close (BR-04).");
            }
            close.Status = MonthlyCloseStatus.RETURNED;
            close.ReviewComments = request.Comments.Trim();
        }
        else
        {
            close.Status = MonthlyCloseStatus.APPROVED_LOCKED;
            close.ReviewComments = string.IsNullOrWhiteSpace(request.Comments) ? "Approved and locked." : request.Comments.Trim();
        }

        close.ReviewedBy = _currentUser.Email ?? "system";
        close.ReviewedAtUtc = now;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_FINANCE,
            CountryCode = close.CountryCode,
            Severity = request.Approve ? NotificationSeverity.INFO : NotificationSeverity.WARNING,
            Title = request.Approve ? "Monthly Close Approved & Locked" : "Monthly Close Returned",
            Message = $"High Board {(request.Approve ? "approved" : "returned")} {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}: {close.ReviewComments}",
            LinkUrl = "/finance",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "MonthlyClose",
            EntityId: close.Id.ToString(),
            Action: request.Approve ? "MONTHLY_CLOSE_APPROVED" : "MONTHLY_CLOSE_RETURNED",
            Details: close.ReviewComments ?? string.Empty,
            CountryCode: close.CountryCode), cancellationToken);

        return AuthResult<MonthlyCloseWorkspaceDto>.Ok(await BuildWorkspaceDtoAsync(close, cancellationToken));
    }

    public async Task<AuthResult<PostCloseAdjustmentDto>> CreatePostCloseAdjustmentAsync(
        Guid monthlyCloseId,
        CreatePostCloseAdjustmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.COUNTRY_FINANCE)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(403, "Only Country Finance can submit Post-Close Adjustments.");
        }

        MonthlyCloseEntity? close = await LoadCloseGraphByIdAsync(monthlyCloseId, cancellationToken);
        if (close is null)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(404, "Monthly Close not found.");
        }

        if (!IsCountryAllowed(close.CountryCode))
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(403, $"Forbidden: cannot adjust '{close.CountryCode}'.");
        }

        // BR-22: Post-Close Adjustment only on APPROVED_LOCKED months
        if (close.Status != MonthlyCloseStatus.APPROVED_LOCKED)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(
                422,
                "Post-Close Adjustments can only be created on APPROVED_LOCKED months (BR-22).");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(422, "A reason is required for Post-Close Adjustments.");
        }

        if (string.IsNullOrWhiteSpace(request.QbAccountCode))
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(422, "QbAccountCode is required.");
        }

        if (request.AmountDeltaLocal == 0m)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(422, "AmountDeltaLocal cannot be zero.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        PostCloseAdjustment adj = new()
        {
            Id = Guid.NewGuid(),
            MonthlyCloseId = close.Id,
            ProjectId = request.ProjectId,
            QbAccountCode = request.QbAccountCode.Trim(),
            MetricCategory = request.MetricCategory,
            AmountDeltaLocal = request.AmountDeltaLocal,
            Reason = request.Reason.Trim(),
            Status = PostCloseAdjustmentStatus.PENDING,
            SubmittedBy = _currentUser.Email ?? "system",
            SubmittedAtUtc = now,
            Source = DataSourceChannel.MANUAL,
            ImportedBy = _currentUser.Email,
            ImportedAtUtc = now
        };

        _dbContext.PostCloseAdjustments.Add(adj);
        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.HIGH_BOARD,
            CountryCode = close.CountryCode,
            Severity = NotificationSeverity.WARNING,
            Title = "Post-Close Adjustment Submitted",
            Message = $"{_currentUser.FullName} submitted a Post-Close Adjustment for {close.CountryCode} {close.FiscalYear}-{close.MonthIndex:00}.",
            LinkUrl = "/board",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "PostCloseAdjustment",
            EntityId: adj.Id.ToString(),
            Action: "POST_CLOSE_ADJUSTMENT_CREATED",
            Details: $"{adj.MetricCategory} delta={adj.AmountDeltaLocal}: {adj.Reason}",
            CountryCode: close.CountryCode), cancellationToken);

        string? projectCode = request.ProjectId.HasValue
            ? await _dbContext.Projects.AsNoTracking().Where(p => p.Id == request.ProjectId.Value).Select(p => p.Code).FirstOrDefaultAsync(cancellationToken)
            : null;

        return AuthResult<PostCloseAdjustmentDto>.Ok(MapAdjustmentDto(adj, projectCode));
    }

    public async Task<AuthResult<PostCloseAdjustmentDto>> ReviewPostCloseAdjustmentAsync(
        Guid adjustmentId,
        ReviewDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.HIGH_BOARD)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(403, "Only High Board can review Post-Close Adjustments.");
        }

        PostCloseAdjustment? adj = await _dbContext.PostCloseAdjustments
            .Include(a => a.MonthlyClose)
            .FirstOrDefaultAsync(a => a.Id == adjustmentId, cancellationToken);

        if (adj is null || adj.MonthlyClose is null)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(404, "Post-Close Adjustment not found.");
        }

        if (adj.Status != PostCloseAdjustmentStatus.PENDING)
        {
            return AuthResult<PostCloseAdjustmentDto>.Fail(422, $"Adjustment is already {adj.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!request.Approve)
        {
            if (string.IsNullOrWhiteSpace(request.Comments))
            {
                return AuthResult<PostCloseAdjustmentDto>.Fail(422, "Comments are required when rejecting a Post-Close Adjustment (BR-04).");
            }
            adj.Status = PostCloseAdjustmentStatus.REJECTED;
            adj.ReviewComments = request.Comments.Trim();
        }
        else
        {
            adj.Status = PostCloseAdjustmentStatus.APPROVED_NEXT_PERIOD;
            adj.ReviewComments = string.IsNullOrWhiteSpace(request.Comments) ? "Approved for next open period." : request.Comments.Trim();
        }

        adj.ReviewedBy = _currentUser.Email ?? "system";
        adj.ReviewedAtUtc = now;

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            TargetRole = UserRole.COUNTRY_FINANCE,
            CountryCode = adj.MonthlyClose.CountryCode,
            Severity = request.Approve ? NotificationSeverity.INFO : NotificationSeverity.WARNING,
            Title = request.Approve ? "Post-Close Adjustment Approved" : "Post-Close Adjustment Rejected",
            Message = $"High Board {(request.Approve ? "approved" : "rejected")} adjustment on {adj.MonthlyClose.CountryCode} {adj.MonthlyClose.FiscalYear}-{adj.MonthlyClose.MonthIndex:00}: {adj.ReviewComments}",
            LinkUrl = "/finance",
            CreatedAtUtc = now
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(new AuditWriteRequest(
            EntityType: "PostCloseAdjustment",
            EntityId: adj.Id.ToString(),
            Action: request.Approve ? "POST_CLOSE_ADJUSTMENT_APPROVED" : "POST_CLOSE_ADJUSTMENT_REJECTED",
            Details: adj.ReviewComments ?? string.Empty,
            CountryCode: adj.MonthlyClose.CountryCode), cancellationToken);

        string? projectCode = adj.ProjectId.HasValue
            ? await _dbContext.Projects.AsNoTracking().Where(p => p.Id == adj.ProjectId.Value).Select(p => p.Code).FirstOrDefaultAsync(cancellationToken)
            : null;

        return AuthResult<PostCloseAdjustmentDto>.Ok(MapAdjustmentDto(adj, projectCode));
    }

    private Task<MonthlyCloseEntity?> LoadCloseGraphAsync(
        string countryCode,
        int fiscalYear,
        int monthIndex,
        CancellationToken cancellationToken) =>
        _dbContext.MonthlyCloses
            .Include(m => m.Country)
            .Include(m => m.ActualsRecords)
                .ThenInclude(a => a.Project)
            .Include(m => m.ReconciliationExceptions)
            .Include(m => m.PostCloseAdjustments)
            .FirstOrDefaultAsync(m => m.CountryCode == countryCode && m.FiscalYear == fiscalYear && m.MonthIndex == monthIndex, cancellationToken);

    private Task<MonthlyCloseEntity?> LoadCloseGraphByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _dbContext.MonthlyCloses
            .Include(m => m.Country)
            .Include(m => m.ActualsRecords)
                .ThenInclude(a => a.Project)
            .Include(m => m.ReconciliationExceptions)
            .Include(m => m.PostCloseAdjustments)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    private async Task<MonthlyCloseWorkspaceDto> BuildWorkspaceDtoAsync(
        MonthlyCloseEntity close,
        CancellationToken cancellationToken)
    {
        List<MonthlyCloseProjectRefDto> projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.CountryCode == close.CountryCode)
            .OrderBy(p => p.Code)
            .Select(p => new MonthlyCloseProjectRefDto(p.Id, p.Code, p.Name))
            .ToListAsync(cancellationToken);

        projects = projects.OrderBy(p => p.Code, NaturalStringComparer.Instance).ToList();

        Dictionary<Guid, string> projectCodes = projects.ToDictionary(p => p.Id, p => p.Code);

        // Compute forecast baseline for this month index if an AnnualForecast exists
        Dictionary<FinancialMetricCategory, decimal> forecastByCategory = new();
        AnnualForecast? forecast = await _dbContext.AnnualForecasts
            .AsNoTracking()
            .AsSplitQuery()
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.SiteTypes)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.SubcoLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.MaterialLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.CogsOtherDetails)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.MiscLines)
            .Include(f => f.ProjectLines).ThenInclude(pl => pl.Milestones)
            .Include(f => f.ResourceLines)
            .Include(f => f.GaLines)
            .FirstOrDefaultAsync(f => f.CountryCode == close.CountryCode && f.FiscalYear == close.FiscalYear, cancellationToken);

        if (forecast is not null)
        {
            ForecastPnlResult pnl = _financeEngine.ComputeForecastPnl(forecast);
            int idx = close.MonthIndex - 1;
            forecastByCategory[FinancialMetricCategory.SALES] = pnl.MonthlySales[idx];
            forecastByCategory[FinancialMetricCategory.COGS_RESOURCES] = pnl.MonthlyCogsResources[idx];
            forecastByCategory[FinancialMetricCategory.COGS_SUBCO] = pnl.MonthlyCogsSubco[idx];
            forecastByCategory[FinancialMetricCategory.COGS_MATERIALS] = pnl.MonthlyCogsMaterials[idx];
            forecastByCategory[FinancialMetricCategory.COGS_OTHER] = pnl.MonthlyCogsOther[idx];
            forecastByCategory[FinancialMetricCategory.COGS_MISC] = pnl.MonthlyMisc[idx];
            forecastByCategory[FinancialMetricCategory.GA] = pnl.MonthlyGa[idx];
            forecastByCategory[FinancialMetricCategory.OTHER_OPEX] = 0m;
        }

        List<MonthlyCloseVarianceRowDto> variance = Enum.GetValues<FinancialMetricCategory>()
            .Select(cat =>
            {
                decimal fc = forecastByCategory.GetValueOrDefault(cat, 0m);
                // Prefer QUICKBOOKS or CSV_FALLBACK if present alongside ERP so we don't double-count dual-system rows
                List<ActualsRecord> catRows = close.ActualsRecords.Where(a => a.MetricCategory == cat).ToList();
                decimal act = catRows.Any(a => a.SourceSystem == ActualsSourceSystem.ERP)
                    ? catRows.Where(a => a.SourceSystem == ActualsSourceSystem.ERP).Sum(a => a.AmountLocal)
                    : catRows.Sum(a => a.AmountLocal);
                decimal diff = act - fc;
                decimal? pct = fc != 0m ? diff / fc : null;
                return new MonthlyCloseVarianceRowDto(cat, fc, act, diff, pct);
            })
            .ToList();

        List<ActualsRecordDto> actualDtos = close.ActualsRecords
            .OrderBy(a => a.MetricCategory)
            .ThenBy(a => a.SourceSystem)
            .ThenBy(a => a.QbAccountCode)
            .Select(a => new ActualsRecordDto(
                a.Id,
                a.ProjectId,
                a.ProjectId.HasValue ? projectCodes.GetValueOrDefault(a.ProjectId.Value) : null,
                a.SourceSystem,
                a.QbAccountCode,
                a.MetricCategory,
                a.AmountLocal,
                a.ExternalReference,
                a.Source))
            .ToList();

        List<ReconciliationExceptionDto> exceptionDtos = close.ReconciliationExceptions
            .OrderBy(e => e.Status)
            .ThenByDescending(e => e.CreatedAtUtc)
            .Select(MapExceptionDto)
            .ToList();

        List<PostCloseAdjustmentDto> adjustmentDtos = close.PostCloseAdjustments
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Select(a => MapAdjustmentDto(a, a.ProjectId.HasValue ? projectCodes.GetValueOrDefault(a.ProjectId.Value) : null))
            .ToList();

        int openErrors = close.ReconciliationExceptions.Count(e => e.Status == ExceptionStatus.OPEN && e.Severity == ExceptionSeverity.ERROR);
        int openWarnings = close.ReconciliationExceptions.Count(e => e.Status == ExceptionStatus.OPEN && e.Severity == ExceptionSeverity.WARNING);

        return new MonthlyCloseWorkspaceDto(
            close.Id,
            close.CountryCode,
            close.Country?.Name ?? close.CountryCode,
            close.Country?.CurrencyCode ?? "XOF",
            close.FiscalYear,
            close.MonthIndex,
            close.Status,
            close.LastErpSyncAtUtc,
            close.LastQbSyncAtUtc,
            close.SubmittedBy,
            close.SubmittedAtUtc,
            close.ReviewedBy,
            close.ReviewedAtUtc,
            close.ReviewComments,
            openErrors,
            openWarnings,
            actualDtos,
            exceptionDtos,
            adjustmentDtos,
            variance,
            projects);
    }

    private static ReconciliationExceptionDto MapExceptionDto(ReconciliationException e) => new(
        e.Id,
        e.SourceType,
        e.Severity,
        e.Status,
        e.ProjectCode,
        e.QbAccountCode,
        e.Description,
        e.SourceValue,
        e.TargetValue,
        e.ResolutionNote,
        e.ResolvedBy,
        e.ResolvedAtUtc,
        e.CreatedAtUtc);

    private static PostCloseAdjustmentDto MapAdjustmentDto(PostCloseAdjustment a, string? projectCode) => new(
        a.Id,
        a.ProjectId,
        projectCode,
        a.QbAccountCode,
        a.MetricCategory,
        a.AmountDeltaLocal,
        a.Reason,
        a.Status,
        a.SubmittedBy,
        a.SubmittedAtUtc,
        a.ReviewedBy,
        a.ReviewedAtUtc,
        a.ReviewComments);

    private bool IsCountryAllowed(string countryCode) =>
        _currentUser.IsGlobalScope ||
        string.Equals(_currentUser.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase);
}
