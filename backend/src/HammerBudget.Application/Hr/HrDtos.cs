using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Hr;

/// <summary>
/// HR-facing staff compensation line. Intentionally omits ProjectId per BR-07
/// so Country HR cannot view or modify project/G&A allocations.
/// </summary>
public sealed record HrStaffLineDto(
    Guid Id,
    string EmployeeId,
    string FullName,
    string Position,
    ResourceAllocationType AllocationType,
    int StartMonth,
    int EndMonth,
    decimal NetSalaryLocal,
    decimal SalaryTaxLocal,
    decimal SocInsEmpLocal,
    decimal SocInsCoLocal,
    decimal TrainingAmountLocal,
    int TrainingMonth,
    decimal CoursesAmountLocal,
    int CoursesMonth,
    decimal MonthlyCostLocal,
    decimal AnnualCostLocal);

public sealed record HrStaffWorkspaceDto(
    Guid ForecastId,
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    int FiscalYear,
    ForecastStatus ForecastStatus,
    int ForecastVersion,
    int TotalHeadcount,
    int UnassignedCount,
    int AssignedCount,
    decimal TotalAnnualPayrollLocal,
    IReadOnlyList<HrStaffLineDto> Staff);

public sealed record UpsertHrStaffLineDto(
    Guid? Id,
    string EmployeeId,
    string FullName,
    string Position,
    int StartMonth,
    int EndMonth,
    decimal NetSalaryLocal,
    decimal SalaryTaxLocal,
    decimal SocInsEmpLocal,
    decimal SocInsCoLocal,
    decimal TrainingAmountLocal,
    int TrainingMonth,
    decimal CoursesAmountLocal,
    int CoursesMonth);

public sealed record SaveHrStaffRequest(
    IReadOnlyList<UpsertHrStaffLineDto> Staff);
