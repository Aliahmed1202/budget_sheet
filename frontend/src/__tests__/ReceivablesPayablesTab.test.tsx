import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ReceivablesPayablesTab } from '../pages/manager/tabs/ReceivablesPayablesTab';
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
      openingAccruedRevenueLocal: 1_200_000,
      openingAccountsReceivableLocal: 600_000,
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
      miscLocal: new Array(12).fill(0),
      totalDirectCogsAndMiscLocal: new Array(12).fill(500_000),
      grossProfitLocal: new Array(12).fill(500_000),
      grossMarginPct: new Array(12).fill(50),
      qb51Breakdown: {
        '2030': new Array(12).fill(400_000),
        '2034': new Array(12).fill(100_000),
      },
    },
  },
  projectInvoicingByProjectId: {
    'p-1': {
      salesInvoicingLocal: new Array(12).fill(1_000_000),
      accruedInvoicingLocal: [1_200_000, ...new Array(11).fill(0)],
      totalInvoicingBeforeVatLocal: [2_200_000, ...new Array(11).fill(1_000_000)],
      arInclVatLocal: [2_596_000, ...new Array(11).fill(1_180_000)],
      whtPayableLocal: [66_000, ...new Array(11).fill(30_000)],
      cashInflowLocal: [534_000, ...new Array(11).fill(1_150_000)],
      totalSalesLocal: 12_000_000,
      totalInvoicedInYearLocal: 13_200_000,
      carriedToAccruedLocal: 0,
    },
  },
  pnlSummary: {
    monthlySales: new Array(12).fill(1_000_000),
    monthlyActivities: new Array(12).fill(10),
    monthlyCogsResources: new Array(12).fill(400_000),
    monthlyCogsSubco: new Array(12).fill(100_000),
    monthlyCogsMaterials: new Array(12).fill(0),
    monthlyCogsOther: new Array(12).fill(0),
    monthlyTotalCogs: new Array(12).fill(500_000),
    monthlyGrossProfit: new Array(12).fill(500_000),
    monthlyGa: new Array(12).fill(100_000),
    monthlyMisc: new Array(12).fill(0),
    monthlyNetProfit: new Array(12).fill(400_000),
    totalSales: 12_000_000,
    totalActivities: 120,
    avgPrice: 100_000,
    totalCogsResources: 4_800_000,
    totalCogsSubco: 1_200_000,
    totalCogsMaterials: 0,
    totalCogsOther: 0,
    totalCogs: 6_000_000,
    cogsPctOfSales: 50,
    totalGrossProfit: 6_000_000,
    grossMarginPct: 50,
    totalGa: 1_200_000,
    gaPctOfSales: 10,
    totalMisc: 0,
    totalNetProfit: 4_800_000,
    netProfitMarginPct: 40,
  },
  cashFlowRows: [],
};

describe('ReceivablesPayablesTab', () => {
  it('renders read-only R (Receivables) and P (Payables) views with zero inputs and accurate roll-forwards', () => {
    const { container } = render(<ReceivablesPayablesTab workspace={sampleWorkspace} />);

    // Strictly read-only in R view
    expect(container.querySelectorAll('input').length).toBe(0);
    expect(screen.getByText(/R1\. Opening Accrued Revenues Forecasted Invoicing/i)).toBeInTheDocument();
    expect(screen.getByText(/R8\. Forecasted Accounts Receivable Ending Balance/i)).toBeInTheDocument();
    // Opening Accrued = 1,200,000 XOF
    expect(screen.getAllByText('1,200,000 XOF').length).toBeGreaterThan(0);

    // Switch to P — Payables view
    fireEvent.click(screen.getByRole('button', { name: /P — Payables/i }));
    expect(container.querySelectorAll('input').length).toBe(0);
    expect(screen.getByText(/P1\. Accounts Payable Forecasted Cash Outflow/i)).toBeInTheDocument();
    expect(screen.getByText(/P2\. Accrued Expenses Forecasted Cash Outflow/i)).toBeInTheDocument();
    expect(screen.getByText(/P3\. Operation Expenses Forecasted Cost/i)).toBeInTheDocument();
    expect(screen.getByText(/P4\. Operation Expenses Forecasted Cash Outflow/i)).toBeInTheDocument();
    expect(screen.getByText(/P5\. Total Forecasted Cash Outflow/i)).toBeInTheDocument();
    expect(screen.getByText(/P6\. Forecasted Liabilities Ending Balance/i)).toBeInTheDocument();

    // FY Cost = 12 * (400k + 100k + 100k) = 7,200,000 XOF
    expect(screen.getAllByText('7,200,000 XOF').length).toBeGreaterThan(0);
    // Dec Ending Payables Balance = 1 month lag on 2030 (400k) + 2034 (100k) = 500,000 XOF
    expect(screen.getAllByText('500,000 XOF').length).toBeGreaterThan(0);

    // Toggle USD (7,200,000 / 600 = 12,000 USD)
    fireEvent.click(screen.getByRole('button', { name: /Currency:/i }));
    expect(screen.getAllByText('12,000 USD').length).toBeGreaterThan(0);
  });
});
