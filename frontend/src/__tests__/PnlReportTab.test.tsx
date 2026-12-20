import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { PnlReportTab } from '../pages/manager/tabs/PnlReportTab';
import type { ForecastWorkspaceDto } from '../types/forecast';

const sampleWorkspace: ForecastWorkspaceDto = {
  id: 'fc-1',
  countryCode: 'BJ',
  countryName: 'Benin',
  currencyCode: 'XOF',
  currencyDecimals: 0,
  fiscalYear: 2026,
  version: 1,
  status: 'DRAFT',
  assignedPreparerRole: 'COUNTRY_MANAGER',
  financeDelegationRequestStatus: null,
  financeDelegationRequestNote: null,
  reviewComments: null,
  rowVersionBase64: 'AAAA',
  taxFx: { fxRateToUsd: 600, vatRate: 0.18, whtRate: 0.03 },
  projects: [
    {
      id: 'p-1',
      code: 'BENIN-1',
      customer: 'Huawei',
      name: 'Huawei TE',
      sector: 'TE',
      qbCostCenter: '101',
      paymentTermsValue: 1,
      paymentTermsUnit: 'MONTHS',
      openingAccruedRevenueLocal: 0,
      openingAccountsReceivableLocal: 0,
      status: 'ACTIVE',
    },
  ],
  projectLines: [],
  resourceLines: [],
  gaLines: [
    {
      id: 'ga-1',
      department: 'Executive & Admin',
      category: 'Office rent',
      qbAccountCode: '30291',
      monthlyAmountLocal: new Array(12).fill(100_000),
      source: 'MANUAL',
    },
  ],
  cashFlowInput: {
    openingCashLocal: 0,
    investingOutflowLocal: new Array(12).fill(0),
    financeInflowLocal: new Array(12).fill(0),
    financeOutflowLocal: new Array(12).fill(0),
  },
  projectMetricsByProjectId: {
    'p-1': {
      activities: new Array(12).fill(10),
      salesLocal: new Array(12).fill(1_000_000),
      salesInclVatLocal: new Array(12).fill(1_180_000),
      avgPriceLocal: new Array(12).fill(100_000),
      cogsResourcesLocal: new Array(12).fill(400_000),
      cogsSubcoLocal: new Array(12).fill(100_000),
      cogsMaterialsLocal: new Array(12).fill(0),
      cogsOtherLocal: new Array(12).fill(0),
      totalCogsLocal: new Array(12).fill(500_000),
      miscLocal: new Array(12).fill(50_000),
      totalDirectCogsAndMiscLocal: new Array(12).fill(550_000),
      grossProfitLocal: new Array(12).fill(450_000),
      grossMarginPct: new Array(12).fill(45),
      qb51Breakdown: {},
    },
  },
  projectInvoicingByProjectId: {},
  pnlSummary: {
    monthlySales: new Array(12).fill(1_000_000),
    monthlyActivities: new Array(12).fill(10),
    monthlyCogsResources: new Array(12).fill(400_000),
    monthlyCogsSubco: new Array(12).fill(100_000),
    monthlyCogsMaterials: new Array(12).fill(0),
    monthlyCogsOther: new Array(12).fill(0),
    monthlyTotalCogs: new Array(12).fill(500_000),
    monthlyGrossProfit: new Array(12).fill(450_000),
    monthlyGa: new Array(12).fill(100_000),
    monthlyMisc: new Array(12).fill(50_000),
    monthlyNetProfit: new Array(12).fill(350_000),
    totalSales: 12_000_000,
    totalActivities: 120,
    avgPrice: 100_000,
    totalCogsResources: 4_800_000,
    totalCogsSubco: 1_200_000,
    totalCogsMaterials: 0,
    totalCogsOther: 0,
    totalCogs: 6_000_000,
    cogsPctOfSales: 50,
    totalGrossProfit: 5_400_000,
    grossMarginPct: 45,
    totalGa: 1_200_000,
    gaPctOfSales: 10,
    totalMisc: 600_000,
    totalNetProfit: 4_200_000,
    netProfitMarginPct: 35,
  },
  cashFlowRows: [],
};

describe('PnlReportTab', () => {
  it('renders read-only auto-calculated P&L with zero editable inputs and supports USD toggle', () => {
    const { container } = render(<PnlReportTab workspace={sampleWorkspace} />);

    // Strictly read-only: zero <input> elements
    expect(container.querySelectorAll('input').length).toBe(0);

    expect(screen.getByText(/Read-Only • Auto-Calculated/i)).toBeInTheDocument();
    expect(screen.getAllByText('12,000,000 XOF').length).toBeGreaterThan(0);
    expect(screen.getAllByText('4,200,000 XOF').length).toBeGreaterThan(0);

    // Toggle to USD (12,000,000 / 600 = 20,000 USD; 4,200,000 / 600 = 7,000 USD)
    fireEvent.click(screen.getByRole('button', { name: /Currency:/i }));
    expect(screen.getAllByText('20,000 USD').length).toBeGreaterThan(0);
    expect(screen.getAllByText('7,000 USD').length).toBeGreaterThan(0);
  });

  it('allows editing Other Revenue and 3 Other Expenses lines when canEdit is true and separates EBITDA from Net Profit', () => {
    const onChangeOtherRevenue = vi.fn();
    const onChangeOtherExpensesBreakdown = vi.fn();
    const withOther: ForecastWorkspaceDto = {
      ...sampleWorkspace,
      otherRevenue: {
        salesLocal: [1_000_000, ...new Array(11).fill(0)],
        cogsLocal: [400_000, ...new Array(11).fill(0)],
      },
      otherExpensesBreakdown: {
        depreciationExpensesLocal: [300_000, ...new Array(11).fill(0)],
        exchangeGainLossLocal: [100_000, ...new Array(11).fill(0)],
        interestExpenseLocal: [100_000, ...new Array(11).fill(0)],
      },
    };

    const { container } = render(
      <PnlReportTab
        workspace={withOther}
        canEdit={true}
        onChangeOtherRevenue={onChangeOtherRevenue}
        onChangeOtherExpensesBreakdown={onChangeOtherExpensesBreakdown}
      />,
    );

    // 12 Other Revenue Sales + 12 Other Revenue COGS + 36 (3 * 12) Other Expenses lines = 60
    expect(container.querySelectorAll('input').length).toBe(60);
    // Consolidated Sales = 12,000,000 + 1,000,000 = 13,000,000 XOF
    expect(screen.getAllByText('13,000,000 XOF').length).toBeGreaterThan(0);
    // EBITDA = 4,200,000 + 600,000 = 4,800,000 XOF
    expect(screen.getAllByText('4,800,000 XOF').length).toBeGreaterThan(0);
    // Total Other Expenses = 300k + 100k + 100k = 500,000 XOF
    expect(screen.getAllByText('500,000 XOF').length).toBeGreaterThan(0);
    // Net Profit = EBITDA (4,800,000) - Other Expenses (500,000) = 4,300,000 XOF
    expect(screen.getAllByText('4,300,000 XOF').length).toBeGreaterThan(0);

    const janSalesInput = screen.getByLabelText('Other Revenue Jan') as HTMLInputElement;
    fireEvent.change(janSalesInput, { target: { value: '2500000' } });
    fireEvent.blur(janSalesInput);
    expect(onChangeOtherRevenue).toHaveBeenCalledWith({
      salesLocal: [2_500_000, ...new Array(11).fill(0)],
      cogsLocal: [400_000, ...new Array(11).fill(0)],
    });
  });
});
