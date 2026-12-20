using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using HammerBudget.Application.Ingestion;

namespace HammerBudget.Infrastructure.Ingestion;

public sealed class ExcelTemplateService : IExcelTemplateService
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
    public const int MaxRowCount = 50_000;
    public const string TemplateSchemaVersion = "1.0";

    private static readonly IReadOnlyDictionary<string, string[]> DatasetHeaders =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [DatasetNames.Projects] = ["Code", "Customer", "Name", "Sector", "QbCostCenter", "PaymentTermsValue", "PaymentTermsUnit", "OpeningAccruedRevenueLocal", "OpeningAccountsReceivableLocal"],
            [DatasetNames.SalesSiteTypes] = ["ProjectCode", "TypeCode", "Description", "UnitPriceLocal", "M01", "M02", "M03", "M04", "M05", "M06", "M07", "M08", "M09", "M10", "M11", "M12"],
            [DatasetNames.HrStaff] = ["EmployeeId", "FullName", "Position", "StartMonth", "EndMonth", "NetSalaryLocal", "SalaryTaxLocal", "SocInsEmpLocal", "SocInsCoLocal", "TrainingAmountLocal", "TrainingMonth", "CoursesAmountLocal", "CoursesMonth"],
            [DatasetNames.Resources] = ["EmployeeId", "FullName", "Position", "AllocationType", "ProjectCode", "StartMonth", "EndMonth", "NetSalaryLocal", "SalaryTaxLocal", "SocInsEmpLocal", "SocInsCoLocal", "TrainingAmountLocal", "TrainingMonth", "CoursesAmountLocal", "CoursesMonth"],
            [DatasetNames.Subco] = ["ProjectCode", "SiteTypeCode", "Description", "SubcoPct", "AvgCostLocal"],
            [DatasetNames.Material] = ["ProjectCode", "SiteTypeCode", "ItemDescription", "UnitsPerSite", "UnitCostLocal"],
            [DatasetNames.Others] = ["ProjectCode", "Category", "ItemType", "Description", "QbAccountCode", "Unit", "UnitRateLocal", "M01", "M02", "M03", "M04", "M05", "M06", "M07", "M08", "M09", "M10", "M11", "M12"],
            [DatasetNames.Misc] = ["ProjectCode", "Description", "QbAccountCode", "M01", "M02", "M03", "M04", "M05", "M06", "M07", "M08", "M09", "M10", "M11", "M12"],
            [DatasetNames.CountryGa] = ["Department", "Category", "QbAccountCode", "M01", "M02", "M03", "M04", "M05", "M06", "M07", "M08", "M09", "M10", "M11", "M12"],
            [DatasetNames.Milestones] = ["ProjectCode", "SlotOrder", "BillingPct", "DurationValue", "DurationUnit"],
            [DatasetNames.CashFlow] = ["OpeningCashLocal", "InvestingOutflowM01", "FinanceInflowM01", "FinanceOutflowM01"],
            [DatasetNames.Actuals] = ["MonthIndex", "ProjectCode", "QbAccountCode", "MetricCategory", "AmountLocal", "SourceSystem", "ExternalReference"],
            [DatasetNames.TaxFx] = ["FiscalYear", "FxRateToUsd", "VatRate", "WhtRate"],
            [DatasetNames.QbMappings] = ["QbAccountCode", "MetricCategory", "IsActive"],
            [DatasetNames.Users] = ["FullName", "Email", "Role", "CountryCode", "AuthProvider", "MfaEnforced"]
        };

    public byte[] GenerateTemplateXlsx(string datasetName)
    {
        if (!DatasetHeaders.TryGetValue(datasetName, out string[]? headers))
        {
            throw new ArgumentException($"Unknown dataset '{datasetName}'.", nameof(datasetName));
        }

        using var workbook = new XLWorkbook();
        var dataSheet = workbook.Worksheets.Add("Data");

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = dataSheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2FF");
        }
        dataSheet.Columns().AdjustToContents();

        var metaSheet = workbook.Worksheets.Add("Instructions");
        metaSheet.Cell(1, 1).Value = "Dataset";
        metaSheet.Cell(1, 2).Value = datasetName.ToUpperInvariant();
        metaSheet.Cell(2, 1).Value = "SchemaVersion";
        metaSheet.Cell(2, 2).Value = TemplateSchemaVersion;
        metaSheet.Cell(3, 1).Value = "Rules";
        metaSheet.Cell(3, 2).Value = "Do not rename header columns in 'Data'. Macros (.xlsm) and external links are rejected.";
        metaSheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public (IReadOnlyList<Dictionary<string, string?>> Rows, string FileHashSha256) ParseFile(
        Stream fileStream,
        string fileName,
        long fileSizeBytes)
    {
        if (fileSizeBytes <= 0 || fileSizeBytes > MaxFileSizeBytes)
        {
            throw new InvalidOperationException($"File size must be between 1 byte and {MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".xlsm")
        {
            throw new InvalidOperationException("Macro-enabled workbooks (.xlsm) are rejected for security.");
        }

        if (ext is not (".xlsx" or ".csv"))
        {
            throw new InvalidOperationException("Only .xlsx and .csv files are supported.");
        }

        using var ms = new MemoryStream();
        fileStream.CopyTo(ms);
        byte[] bytes = ms.ToArray();
        if (bytes.Length > MaxFileSizeBytes)
        {
            throw new InvalidOperationException("File exceeds maximum allowed size.");
        }

        string sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        ms.Position = 0;

        if (ext == ".xlsx")
        {
            // Magic bytes check for ZIP/OOXML (PK\x03\x04)
            if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B || bytes[2] != 0x03 || bytes[3] != 0x04)
            {
                throw new InvalidOperationException("File header does not match a valid .xlsx OOXML archive.");
            }

            return (ParseXlsx(ms), sha256);
        }

        return (ParseCsv(bytes), sha256);
    }

    private static IReadOnlyList<Dictionary<string, string?>> ParseXlsx(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidOperationException("Workbook contains no worksheets.");

        var range = sheet.RangeUsed();
        if (range is null)
        {
            return [];
        }

        int rowCount = range.RowCount();
        if (rowCount - 1 > MaxRowCount)
        {
            throw new InvalidOperationException($"Row count exceeds maximum cap of {MaxRowCount}.");
        }

        int colCount = range.ColumnCount();
        var headers = new string[colCount];
        for (int c = 1; c <= colCount; c++)
        {
            headers[c - 1] = range.Cell(1, c).GetString().Trim();
        }

        var rows = new List<Dictionary<string, string?>>(Math.Max(0, rowCount - 1));
        for (int r = 2; r <= rowCount; r++)
        {
            var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            bool anyNonEmpty = false;
            for (int c = 1; c <= colCount; c++)
            {
                if (string.IsNullOrEmpty(headers[c - 1])) continue;
                string raw = range.Cell(r, c).GetString();
                if (!string.IsNullOrWhiteSpace(raw)) anyNonEmpty = true;
                dict[headers[c - 1]] = SanitizeCellValue(raw);
            }
            if (anyNonEmpty)
            {
                rows.Add(dict);
            }
        }

        return rows;
    }

    private static IReadOnlyList<Dictionary<string, string?>> ParseCsv(byte[] bytes)
    {
        string text = Encoding.UTF8.GetString(bytes);
        string[] lines = text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
        {
            return [];
        }

        if (lines.Length - 1 > MaxRowCount)
        {
            throw new InvalidOperationException($"Row count exceeds maximum cap of {MaxRowCount}.");
        }

        string[] headers = SplitCsvLine(lines[0]);
        var rows = new List<Dictionary<string, string?>>(lines.Length - 1);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = SplitCsvLine(lines[i]);
            var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < headers.Length; c++)
            {
                string val = c < cols.Length ? cols[c] : string.Empty;
                dict[headers[c].Trim()] = SanitizeCellValue(val);
            }
            rows.Add(dict);
        }

        return rows;
    }

    private static string[] SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }
        result.Add(current.ToString());
        return result.ToArray();
    }

    public static string SanitizeCellValue(string raw)
    {
        string trimmed = raw.Trim();
        if (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            // Neutralize CSV/Excel formula injection unless it's a pure negative decimal number
            if (!(trimmed[0] == '-' && decimal.TryParse(trimmed, out _)))
            {
                return "'" + trimmed;
            }
        }
        return trimmed;
    }
}
