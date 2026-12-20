using HammerBudget.Domain.Common;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Domain.Entities;

public class Project : IngestionTrackedEntity, ISoftDeletable
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Sector { get; set; } = string.Empty;
    public string QbCostCenter { get; set; } = string.Empty;
    public decimal PaymentTermsValue { get; set; }
    public DurationUnit PaymentTermsUnit { get; set; } = DurationUnit.DAYS;
    public decimal OpeningAccruedRevenueLocal { get; set; }
    public decimal OpeningAccountsReceivableLocal { get; set; }
    public decimal? VatRateOverride { get; set; }
    public decimal? WhtRateOverride { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.ACTIVE;
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    public Country? Country { get; set; }
}

public class AnnualForecast
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public int Version { get; set; } = 1;
    public ForecastStatus Status { get; set; } = ForecastStatus.DRAFT;
    public UserRole AssignedPreparerRole { get; set; } = UserRole.COUNTRY_MANAGER;
    public DelegationRequestStatus? FinanceDelegationRequestStatus { get; set; }
    public string? FinanceDelegationRequestNote { get; set; }
    public string? FinanceDelegationRequestedBy { get; set; }
    public DateTimeOffset? FinanceDelegationRequestedAtUtc { get; set; }
    public string? ReviewComments { get; set; }
    public string? SubmittedBy { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public decimal OtherRevenueSalesM01 { get; set; }
    public decimal OtherRevenueSalesM02 { get; set; }
    public decimal OtherRevenueSalesM03 { get; set; }
    public decimal OtherRevenueSalesM04 { get; set; }
    public decimal OtherRevenueSalesM05 { get; set; }
    public decimal OtherRevenueSalesM06 { get; set; }
    public decimal OtherRevenueSalesM07 { get; set; }
    public decimal OtherRevenueSalesM08 { get; set; }
    public decimal OtherRevenueSalesM09 { get; set; }
    public decimal OtherRevenueSalesM10 { get; set; }
    public decimal OtherRevenueSalesM11 { get; set; }
    public decimal OtherRevenueSalesM12 { get; set; }

    public decimal OtherRevenueCogsM01 { get; set; }
    public decimal OtherRevenueCogsM02 { get; set; }
    public decimal OtherRevenueCogsM03 { get; set; }
    public decimal OtherRevenueCogsM04 { get; set; }
    public decimal OtherRevenueCogsM05 { get; set; }
    public decimal OtherRevenueCogsM06 { get; set; }
    public decimal OtherRevenueCogsM07 { get; set; }
    public decimal OtherRevenueCogsM08 { get; set; }
    public decimal OtherRevenueCogsM09 { get; set; }
    public decimal OtherRevenueCogsM10 { get; set; }
    public decimal OtherRevenueCogsM11 { get; set; }
    public decimal OtherRevenueCogsM12 { get; set; }

    public decimal OtherExpensesM01 { get; set; }
    public decimal OtherExpensesM02 { get; set; }
    public decimal OtherExpensesM03 { get; set; }
    public decimal OtherExpensesM04 { get; set; }
    public decimal OtherExpensesM05 { get; set; }
    public decimal OtherExpensesM06 { get; set; }
    public decimal OtherExpensesM07 { get; set; }
    public decimal OtherExpensesM08 { get; set; }
    public decimal OtherExpensesM09 { get; set; }
    public decimal OtherExpensesM10 { get; set; }
    public decimal OtherExpensesM11 { get; set; }
    public decimal OtherExpensesM12 { get; set; }

    public decimal DepreciationExpensesM01 { get; set; }
    public decimal DepreciationExpensesM02 { get; set; }
    public decimal DepreciationExpensesM03 { get; set; }
    public decimal DepreciationExpensesM04 { get; set; }
    public decimal DepreciationExpensesM05 { get; set; }
    public decimal DepreciationExpensesM06 { get; set; }
    public decimal DepreciationExpensesM07 { get; set; }
    public decimal DepreciationExpensesM08 { get; set; }
    public decimal DepreciationExpensesM09 { get; set; }
    public decimal DepreciationExpensesM10 { get; set; }
    public decimal DepreciationExpensesM11 { get; set; }
    public decimal DepreciationExpensesM12 { get; set; }

    public decimal ExchangeGainLossM01 { get; set; }
    public decimal ExchangeGainLossM02 { get; set; }
    public decimal ExchangeGainLossM03 { get; set; }
    public decimal ExchangeGainLossM04 { get; set; }
    public decimal ExchangeGainLossM05 { get; set; }
    public decimal ExchangeGainLossM06 { get; set; }
    public decimal ExchangeGainLossM07 { get; set; }
    public decimal ExchangeGainLossM08 { get; set; }
    public decimal ExchangeGainLossM09 { get; set; }
    public decimal ExchangeGainLossM10 { get; set; }
    public decimal ExchangeGainLossM11 { get; set; }
    public decimal ExchangeGainLossM12 { get; set; }

    public decimal InterestExpenseM01 { get; set; }
    public decimal InterestExpenseM02 { get; set; }
    public decimal InterestExpenseM03 { get; set; }
    public decimal InterestExpenseM04 { get; set; }
    public decimal InterestExpenseM05 { get; set; }
    public decimal InterestExpenseM06 { get; set; }
    public decimal InterestExpenseM07 { get; set; }
    public decimal InterestExpenseM08 { get; set; }
    public decimal InterestExpenseM09 { get; set; }
    public decimal InterestExpenseM10 { get; set; }
    public decimal InterestExpenseM11 { get; set; }
    public decimal InterestExpenseM12 { get; set; }

    public Country? Country { get; set; }
    public ICollection<ForecastProjectLine> ProjectLines { get; set; } = new List<ForecastProjectLine>();
    public ICollection<ForecastResourceLine> ResourceLines { get; set; } = new List<ForecastResourceLine>();
    public ICollection<ForecastGaLine> GaLines { get; set; } = new List<ForecastGaLine>();
    public ICollection<ForecastOpeningLiabilityLine> OpeningLiabilityLines { get; set; } = new List<ForecastOpeningLiabilityLine>();
    public ForecastCashFlowInput? CashFlowInput { get; set; }
    public ICollection<ForecastVersionSnapshot> VersionSnapshots { get; set; } = new List<ForecastVersionSnapshot>();
    public ICollection<ForecastChangeRequest> ChangeRequests { get; set; } = new List<ForecastChangeRequest>();
}

public class ForecastVersionSnapshot
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public int Version { get; set; }
    public ForecastStatus Status { get; set; }
    public string SnapshotJson { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }

    public AnnualForecast? Forecast { get; set; }
}

public class ForecastProjectLine : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public Guid ProjectId { get; set; }
    public SalesInputMode SalesInputMode { get; set; } = SalesInputMode.ACTIVITY_DETAIL;
    public decimal AvgPriceLocal { get; set; }
    public decimal AvgQtyM01 { get; set; }
    public decimal AvgQtyM02 { get; set; }
    public decimal AvgQtyM03 { get; set; }
    public decimal AvgQtyM04 { get; set; }
    public decimal AvgQtyM05 { get; set; }
    public decimal AvgQtyM06 { get; set; }
    public decimal AvgQtyM07 { get; set; }
    public decimal AvgQtyM08 { get; set; }
    public decimal AvgQtyM09 { get; set; }
    public decimal AvgQtyM10 { get; set; }
    public decimal AvgQtyM11 { get; set; }
    public decimal AvgQtyM12 { get; set; }
    public decimal PaymentTermsValue { get; set; }
    public DurationUnit PaymentTermsUnit { get; set; } = DurationUnit.DAYS;
    public decimal AccruedInvM01 { get; set; }
    public decimal AccruedInvM02 { get; set; }
    public decimal AccruedInvM03 { get; set; }
    public decimal AccruedInvM04 { get; set; }
    public decimal AccruedInvM05 { get; set; }
    public decimal AccruedInvM06 { get; set; }
    public decimal AccruedInvM07 { get; set; }
    public decimal AccruedInvM08 { get; set; }
    public decimal AccruedInvM09 { get; set; }
    public decimal AccruedInvM10 { get; set; }
    public decimal AccruedInvM11 { get; set; }
    public decimal AccruedInvM12 { get; set; }
    public string? OpenAssumptions { get; set; }

    public AnnualForecast? Forecast { get; set; }
    public Project? Project { get; set; }
    public ICollection<ForecastSiteType> SiteTypes { get; set; } = new List<ForecastSiteType>();
    public ICollection<ForecastSubcoLine> SubcoLines { get; set; } = new List<ForecastSubcoLine>();
    public ICollection<ForecastMaterialLine> MaterialLines { get; set; } = new List<ForecastMaterialLine>();
    public ICollection<ForecastCogsOtherDetail> CogsOtherDetails { get; set; } = new List<ForecastCogsOtherDetail>();
    public ICollection<ForecastMiscLine> MiscLines { get; set; } = new List<ForecastMiscLine>();
    public ICollection<ForecastMilestone> Milestones { get; set; } = new List<ForecastMilestone>();
}

public class ForecastSiteType : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public string TypeCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal UnitPriceLocal { get; set; }
    public decimal M01 { get; set; }
    public decimal M02 { get; set; }
    public decimal M03 { get; set; }
    public decimal M04 { get; set; }
    public decimal M05 { get; set; }
    public decimal M06 { get; set; }
    public decimal M07 { get; set; }
    public decimal M08 { get; set; }
    public decimal M09 { get; set; }
    public decimal M10 { get; set; }
    public decimal M11 { get; set; }
    public decimal M12 { get; set; }

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastResourceLine : IngestionTrackedEntity, ISoftDeletable
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public ResourceAllocationType AllocationType { get; set; } = ResourceAllocationType.UNASSIGNED;
    public Guid? ProjectId { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public int StartMonth { get; set; } = 1;
    public int EndMonth { get; set; } = 12;
    public decimal NetSalaryLocal { get; set; }
    public decimal SalaryTaxLocal { get; set; }
    public decimal SocInsEmpLocal { get; set; }
    public decimal SocInsCoLocal { get; set; }
    public decimal TrainingAmountLocal { get; set; }
    public int TrainingMonth { get; set; } = 1;
    public decimal CoursesAmountLocal { get; set; }
    public int CoursesMonth { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    public AnnualForecast? Forecast { get; set; }
    public Project? Project { get; set; }
}

public class ForecastSubcoLine : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public string SiteTypeCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal SubcoPct { get; set; }
    public decimal AvgCostLocal { get; set; }

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastMaterialLine : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public string SiteTypeCode { get; set; } = string.Empty;
    public string ItemDescription { get; set; } = string.Empty;
    public decimal UnitsPerSite { get; set; }
    public decimal UnitCostLocal { get; set; }

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastCogsOtherDetail : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string QbAccountCode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public bool IsUsed { get; set; }
    public decimal UnitRateLocal { get; set; }
    public decimal M01 { get; set; }
    public decimal M02 { get; set; }
    public decimal M03 { get; set; }
    public decimal M04 { get; set; }
    public decimal M05 { get; set; }
    public decimal M06 { get; set; }
    public decimal M07 { get; set; }
    public decimal M08 { get; set; }
    public decimal M09 { get; set; }
    public decimal M10 { get; set; }
    public decimal M11 { get; set; }
    public decimal M12 { get; set; }

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastMiscLine : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string QbAccountCode { get; set; } = string.Empty;
    public decimal M01 { get; set; }
    public decimal M02 { get; set; }
    public decimal M03 { get; set; }
    public decimal M04 { get; set; }
    public decimal M05 { get; set; }
    public decimal M06 { get; set; }
    public decimal M07 { get; set; }
    public decimal M08 { get; set; }
    public decimal M09 { get; set; }
    public decimal M10 { get; set; }
    public decimal M11 { get; set; }
    public decimal M12 { get; set; }

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastMilestone : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastProjectLineId { get; set; }
    public int SlotOrder { get; set; }
    public decimal BillingPct { get; set; }
    public decimal DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; } = DurationUnit.DAYS;

    public ForecastProjectLine? ForecastProjectLine { get; set; }
}

public class ForecastGaLine : IngestionTrackedEntity, ISoftDeletable
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public string Department { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string QbAccountCode { get; set; } = string.Empty;
    public decimal M01 { get; set; }
    public decimal M02 { get; set; }
    public decimal M03 { get; set; }
    public decimal M04 { get; set; }
    public decimal M05 { get; set; }
    public decimal M06 { get; set; }
    public decimal M07 { get; set; }
    public decimal M08 { get; set; }
    public decimal M09 { get; set; }
    public decimal M10 { get; set; }
    public decimal M11 { get; set; }
    public decimal M12 { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    public AnnualForecast? Forecast { get; set; }
}

public class ForecastCashFlowInput : IngestionTrackedEntity
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public decimal OpeningCashLocal { get; set; }
    public decimal InvestingOutflowM01 { get; set; }
    public decimal InvestingOutflowM02 { get; set; }
    public decimal InvestingOutflowM03 { get; set; }
    public decimal InvestingOutflowM04 { get; set; }
    public decimal InvestingOutflowM05 { get; set; }
    public decimal InvestingOutflowM06 { get; set; }
    public decimal InvestingOutflowM07 { get; set; }
    public decimal InvestingOutflowM08 { get; set; }
    public decimal InvestingOutflowM09 { get; set; }
    public decimal InvestingOutflowM10 { get; set; }
    public decimal InvestingOutflowM11 { get; set; }
    public decimal InvestingOutflowM12 { get; set; }
    public decimal FinanceInflowM01 { get; set; }
    public decimal FinanceInflowM02 { get; set; }
    public decimal FinanceInflowM03 { get; set; }
    public decimal FinanceInflowM04 { get; set; }
    public decimal FinanceInflowM05 { get; set; }
    public decimal FinanceInflowM06 { get; set; }
    public decimal FinanceInflowM07 { get; set; }
    public decimal FinanceInflowM08 { get; set; }
    public decimal FinanceInflowM09 { get; set; }
    public decimal FinanceInflowM10 { get; set; }
    public decimal FinanceInflowM11 { get; set; }
    public decimal FinanceInflowM12 { get; set; }
    public decimal FinanceOutflowM01 { get; set; }
    public decimal FinanceOutflowM02 { get; set; }
    public decimal FinanceOutflowM03 { get; set; }
    public decimal FinanceOutflowM04 { get; set; }
    public decimal FinanceOutflowM05 { get; set; }
    public decimal FinanceOutflowM06 { get; set; }
    public decimal FinanceOutflowM07 { get; set; }
    public decimal FinanceOutflowM08 { get; set; }
    public decimal FinanceOutflowM09 { get; set; }
    public decimal FinanceOutflowM10 { get; set; }
    public decimal FinanceOutflowM11 { get; set; }
    public decimal FinanceOutflowM12 { get; set; }

    public AnnualForecast? Forecast { get; set; }
}

public class ForecastOpeningLiabilityLine
{
    public Guid Id { get; set; }
    public Guid ForecastId { get; set; }
    public string LiabilityType { get; set; } = "AP";
    public string Description { get; set; } = string.Empty;
    public string CounterpartyOrAccount { get; set; } = string.Empty;
    public string QbAccountCode { get; set; } = string.Empty;
    public decimal OpeningBalanceLocal { get; set; }
    public decimal M01 { get; set; }
    public decimal M02 { get; set; }
    public decimal M03 { get; set; }
    public decimal M04 { get; set; }
    public decimal M05 { get; set; }
    public decimal M06 { get; set; }
    public decimal M07 { get; set; }
    public decimal M08 { get; set; }
    public decimal M09 { get; set; }
    public decimal M10 { get; set; }
    public decimal M11 { get; set; }
    public decimal M12 { get; set; }
    public int SortOrder { get; set; }

    public AnnualForecast? Forecast { get; set; }
}
