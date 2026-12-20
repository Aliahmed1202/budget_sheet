import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ForecastBuilderPage } from '../pages/manager/ForecastBuilderPage';
import type { CurrentUser } from '../types/auth';
import type { ForecastWorkspaceDto } from '../types/forecast';

let currentMockUser: CurrentUser = {
  id: 'mgr-1',
  fullName: 'Benin Manager',
  email: 'mgr.bj@hammer.example',
  role: 'COUNTRY_MANAGER',
  countryCode: 'BJ',
  mfaEnabled: false,
  mfaEnforced: false,
  mustChangePassword: false,
  permissions: ['forecast:read', 'forecast:write', 'forecast:submit'],
};

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: currentMockUser,
    isLoading: false,
    login: vi.fn(),
    verifyMfa: vi.fn(),
    devQuickLogin: vi.fn(),
    logout: vi.fn(),
    logoutAll: vi.fn(),
    refreshUser: vi.fn(),
  }),
}));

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
  taxFx: { fxRateToUsd: 605, vatRate: 0.18, whtRate: 0.03 },
  projects: [
    {
      id: 'p-1',
      code: 'BENIN-2',
      customer: 'Huawei',
      name: 'Huawei NPO',
      sector: 'TE',
      qbCostCenter: '301',
      paymentTermsValue: 1,
      paymentTermsUnit: 'MONTHS',
      openingAccruedRevenueLocal: 1000,
      openingAccountsReceivableLocal: 500,
      status: 'ACTIVE',
    },
  ],
  projectLines: [
    {
      id: 'pl-1',
      projectId: 'p-1',
      salesInputMode: 'ACTIVITY_DETAIL',
      avgPriceLocal: 0,
      monthlyActivityCountOverride: Array(12).fill(0),
      paymentTermsValue: 1,
      paymentTermsUnit: 'MONTHS',
      accruedInvoicingScheduleLocal: Array(12).fill(0),
      openAssumptions: null,
      siteTypes: [],
      subcoLines: [],
      materialLines: [],
      cogsOtherDetails: [],
      miscLines: [],
      milestones: [
        { id: 'ms-1', slotOrder: 1, billingPct: 0.8, durationValue: 30, durationUnit: 'DAYS' },
      ],
    },
  ],
  resourceLines: [],
  gaLines: [],
  cashFlowInput: {
    openingCashLocal: 0,
    investingOutflowLocal: Array(12).fill(0),
    financeInflowLocal: Array(12).fill(0),
    financeOutflowLocal: Array(12).fill(0),
  },
  pnlSummary: {
    monthlySales: Array(12).fill(0),
    monthlyActivities: Array(12).fill(0),
    monthlyCogsResources: Array(12).fill(0),
    monthlyCogsSubco: Array(12).fill(0),
    monthlyCogsMaterials: Array(12).fill(0),
    monthlyCogsOther: Array(12).fill(0),
    monthlyTotalCogs: Array(12).fill(0),
    monthlyGrossProfit: Array(12).fill(0),
    monthlyGa: Array(12).fill(0),
    monthlyMisc: Array(12).fill(0),
    monthlyNetProfit: Array(12).fill(0),
    totalSales: 0,
    totalActivities: 0,
    avgPrice: null,
    totalCogsResources: 0,
    totalCogsSubco: 0,
    totalCogsMaterials: 0,
    totalCogsOther: 0,
    totalCogs: 0,
    cogsPctOfSales: null,
    totalGrossProfit: 0,
    grossMarginPct: null,
    totalGa: 0,
    gaPctOfSales: null,
    totalMisc: 0,
    totalNetProfit: 0,
    netProfitMarginPct: null,
  },
  projectMetricsByProjectId: {},
  projectInvoicingByProjectId: {},
  cashFlowRows: [],
};

describe('ForecastBuilderPage', () => {
  it('blocks Save Draft & Submit when milestones != 100% and reveals Accrued Schedule in Add Project modal', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        status: 200,
        headers: new Headers({ 'content-type': 'application/json' }),
        json: async () => sampleWorkspace,
      }),
    );

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <ForecastBuilderPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/BR-10 Validation Blocked/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Save Draft/i })).toBeDisabled();
    expect(screen.getByRole('button', { name: /Submit to High Board/i })).toBeDisabled();
    expect(screen.getAllByRole('tab')).toHaveLength(9);

    // Open Add Project modal & enter Opening Accrued > 0 -> reveals schedule
    fireEvent.click(screen.getByRole('button', { name: /Add Project/i }));
    const accInput = screen.getByLabelText(/Opening Accrued Revenues Balance/i);
    fireEvent.change(accInput, { target: { value: '120000' } });
    expect(screen.getByLabelText(/Opening Accrued Invoicing Schedule/i)).toBeInTheDocument();
  });

  it('hides Forecast Builder workspace from Country Finance until assigned', async () => {
    currentMockUser = {
      ...currentMockUser,
      id: 'fin-1',
      email: 'fin.bj@hammer.example',
      role: 'COUNTRY_FINANCE',
    };

    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        status: 200,
        headers: new Headers({ 'content-type': 'application/json' }),
        json: async () => sampleWorkspace,
      }),
    );

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <ForecastBuilderPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/Forecast Builder Access Restricted/i)).toBeInTheDocument();
    expect(screen.queryByRole('tablist', { name: /Forecast Builder Tabs/i })).not.toBeInTheDocument();
  });
});
