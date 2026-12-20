import type { UserRole } from './auth';

export type ForecastStatus =
  | 'DRAFT'
  | 'PENDING_MANAGER_APPROVAL'
  | 'SUBMITTED'
  | 'RETURNED'
  | 'APPROVED_LOCKED';

export type DelegationRequestStatus = 'PENDING' | 'APPROVED' | 'DECLINED';
export type SalesInputMode = 'ACTIVITY_DETAIL' | 'AVG_PRICE';
export type DurationUnit = 'DAYS' | 'MONTHS';
export type ResourceAllocationType = 'UNASSIGNED' | 'PROJECT' | 'GA';
export type DataSourceChannel = 'MANUAL' | 'EXCEL' | 'INTEGRATION';

export const MONTHS = [
  'Jan',
  'Feb',
  'Mar',
  'Apr',
  'May',
  'Jun',
  'Jul',
  'Aug',
  'Sep',
  'Oct',
  'Nov',
  'Dec',
] as const;

export interface TaxFxDto {
  fxRateToUsd: number;
  vatRate: number;
  whtRate: number;
}

export interface ProjectSummaryDto {
  id: string;
  code: string;
  customer: string;
  name: string;
  sector: string;
  qbCostCenter: string;
  paymentTermsValue: number;
  paymentTermsUnit: DurationUnit;
  openingAccruedRevenueLocal: number;
  openingAccountsReceivableLocal: number;
  status: string;
  vatRateOverride?: number | null;
  whtRateOverride?: number | null;
}

export interface SiteTypeDto {
  id: string;
  typeCode: string;
  description: string;
  unitPriceLocal: number;
  monthlyQty: number[];
  source: DataSourceChannel;
}

export interface SubcoLineDto {
  id: string;
  siteTypeCode: string;
  description: string;
  subcoPct: number;
  avgCostLocal: number;
  source: DataSourceChannel;
}

export interface MaterialLineDto {
  id: string;
  siteTypeCode: string;
  itemDescription: string;
  unitsPerSite: number;
  unitCostLocal: number;
  source: DataSourceChannel;
}

export interface CogsOtherDetailDto {
  id: string;
  category: string;
  itemType: string;
  description: string;
  qbAccountCode: string;
  unit: string;
  isUsed: boolean;
  unitRateLocal: number;
  monthlyQty: number[];
  source: DataSourceChannel;
}

export interface MiscLineDto {
  id: string;
  description: string;
  qbAccountCode: string;
  monthlyAmountLocal: number[];
  source: DataSourceChannel;
}

export interface MilestoneDto {
  id: string;
  slotOrder: number;
  billingPct: number;
  durationValue: number;
  durationUnit: DurationUnit;
}

export interface ForecastProjectLineDto {
  id: string;
  projectId: string;
  salesInputMode: SalesInputMode;
  avgPriceLocal: number;
  monthlyActivityCountOverride: number[];
  paymentTermsValue: number;
  paymentTermsUnit: DurationUnit;
  accruedInvoicingScheduleLocal: number[];
  openAssumptions: string | null;
  siteTypes: SiteTypeDto[];
  subcoLines: SubcoLineDto[];
  materialLines: MaterialLineDto[];
  cogsOtherDetails: CogsOtherDetailDto[];
  miscLines: MiscLineDto[];
  milestones: MilestoneDto[];
}

export interface ResourceLineDto {
  id: string;
  allocationType: ResourceAllocationType;
  projectId: string | null;
  employeeId: string;
  fullName: string;
  position: string;
  startMonth: number;
  endMonth: number;
  netSalaryLocal: number;
  salaryTaxLocal: number;
  socInsEmpLocal: number;
  socInsCoLocal: number;
  trainingAmountLocal: number;
  trainingMonth: number;
  coursesAmountLocal: number;
  coursesMonth: number;
  source: DataSourceChannel;
}

export interface GaLineDto {
  id: string;
  department: string;
  category: string;
  qbAccountCode: string;
  monthlyAmountLocal: number[];
  source: DataSourceChannel;
}

export interface CashFlowInputDto {
  openingCashLocal: number;
  investingOutflowLocal: number[];
  financeInflowLocal: number[];
  financeOutflowLocal: number[];
}

export interface ProjectMetricsResult {
  activities: number[];
  salesLocal: number[];
  salesInclVatLocal: number[];
  avgPriceLocal: (number | null)[];
  cogsResourcesLocal: number[];
  cogsSubcoLocal: number[];
  cogsMaterialsLocal: number[];
  cogsOtherLocal: number[];
  totalCogsLocal: number[];
  miscLocal: number[];
  totalDirectCogsAndMiscLocal: number[];
  grossProfitLocal: number[];
  grossMarginPct: (number | null)[];
  qb51Breakdown: Record<string, number[]>;
}

export interface ForecastPnlResult {
  monthlySales: number[];
  monthlyActivities: number[];
  monthlyCogsResources: number[];
  monthlyCogsSubco: number[];
  monthlyCogsMaterials: number[];
  monthlyCogsOther: number[];
  monthlyTotalCogs: number[];
  monthlyGrossProfit: number[];
  monthlyGa: number[];
  monthlyMisc: number[];
  monthlyNetProfit: number[];
  totalSales: number;
  totalActivities: number;
  avgPrice: number | null;
  totalCogsResources: number;
  totalCogsSubco: number;
  totalCogsMaterials: number;
  totalCogsOther: number;
  totalCogs: number;
  cogsPctOfSales: number | null;
  totalGrossProfit: number;
  grossMarginPct: number | null;
  totalGa: number;
  gaPctOfSales: number | null;
  totalMisc: number;
  totalNetProfit: number;
  netProfitMarginPct: number | null;
}

export interface ProjectInvoicingResult {
  salesInvoicingLocal: number[];
  accruedInvoicingLocal: number[];
  totalInvoicingBeforeVatLocal: number[];
  arInclVatLocal: number[];
  whtPayableLocal: number[];
  cashInflowLocal: number[];
  totalSalesLocal: number;
  totalInvoicedInYearLocal: number;
  carriedToAccruedLocal: number;
}

export interface MonthlyCashFlowRow {
  monthIndex: number;
  invoicingBeforeVat: number;
  vatAmount: number;
  invoicingAfterVat: number;
  whtPayable: number;
  accruedRevenueBalance: number;
  accountsReceivableBalance: number;
  openingCash: number;
  operatingInflow: number;
  operatingOutflow: number;
  netOperatingCashFlow: number;
  financingCashFlow: number;
  investingCashFlow: number;
  netCashFlow: number;
  closingCash: number;
}

export interface OtherRevenueDto {
  salesLocal: number[];
  cogsLocal: number[];
}

export interface OtherExpensesBreakdownDto {
  depreciationExpensesLocal: number[];
  exchangeGainLossLocal: number[];
  interestExpenseLocal: number[];
}

export interface ForecastWorkspaceDto {
  id: string;
  countryCode: string;
  countryName: string;
  currencyCode: string;
  currencyDecimals: number;
  fiscalYear: number;
  version: number;
  status: ForecastStatus;
  assignedPreparerRole: UserRole;
  financeDelegationRequestStatus: DelegationRequestStatus | null;
  financeDelegationRequestNote: string | null;
  reviewComments: string | null;
  rowVersionBase64: string;
  taxFx: TaxFxDto;
  projects: ProjectSummaryDto[];
  projectLines: ForecastProjectLineDto[];
  resourceLines: ResourceLineDto[];
  gaLines: GaLineDto[];
  cashFlowInput: CashFlowInputDto;
  pnlSummary: ForecastPnlResult;
  projectMetricsByProjectId: Record<string, ProjectMetricsResult>;
  projectInvoicingByProjectId: Record<string, ProjectInvoicingResult>;
  cashFlowRows: MonthlyCashFlowRow[];
  otherRevenue?: OtherRevenueDto;
  otherExpensesLocal?: number[];
  otherExpensesBreakdown?: OtherExpensesBreakdownDto;
  openingLiabilityLines?: OpeningLiabilityLineDto[];
}

export interface OpeningLiabilityLineDto {
  id: string;
  liabilityType: 'AP' | 'ACCRUED' | string;
  description: string;
  counterpartyOrAccount: string;
  qbAccountCode: string;
  openingBalanceLocal: number;
  monthlyOutflowLocal: number[];
  sortOrder: number;
}

export function formatMoney(value: number, currencyCode: string, decimals = 0): string {
  return new Intl.NumberFormat('en-US', {
    minimumFractionDigits: decimals,
    maximumFractionDigits: decimals,
  }).format(value) + ` ${currencyCode}`;
}

export function compareProjectCodeAsc(a: string, b: string): number {
  return a.localeCompare(b, undefined, { numeric: true, sensitivity: 'base' });
}
