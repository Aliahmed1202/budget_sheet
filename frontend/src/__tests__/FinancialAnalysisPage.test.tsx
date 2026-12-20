import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { FinancialAnalysisPage } from '../pages/analysis/FinancialAnalysisPage';

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: {
      email: 'manager@bj.hammer.local',
      fullName: 'Benin Manager',
      role: 'COUNTRY_MANAGER',
      countryCode: 'BJ',
    },
  }),
}));

const mockAnalysis = {
  countryCode: 'BJ',
  countryName: 'Benin',
  currencyCode: 'XOF',
  fiscalYear: 2026,
  inUsd: false,
  totalForecastSales: 12_000_000,
  totalActualSales: 6_000_000,
  totalForecastCogs: 6_000_000,
  totalActualCogs: 3_000_000,
  totalForecastGa: 1_200_000,
  totalActualGa: 600_000,
  totalForecastNetProfit: 4_800_000,
  totalActualNetProfit: 2_400_000,
  totalForecastGrossProfit: 6_000_000,
  totalActualGrossProfit: 3_000_000,
  totalForecastMisc: 0,
  otherRevenueSales: 1_000_000,
  otherRevenueCogs: 400_000,
  otherRevenueGrossProfit: 600_000,
  coreNetProfitExOtherRevenue: 4_200_000,
  costBuckets: {
    resources: 3_600_000,
    subco: 1_400_000,
    materials: 600_000,
    others: 400_000,
    misc: 0,
    ga: 1_200_000,
  },
  monthlySeries: Array.from({ length: 12 }, (_, i) => ({
    monthIndex: i + 1,
    label: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'][i],
    forecastSales: 1_000_000,
    actualSales: 500_000,
    forecastCogs: 500_000,
    actualCogs: 250_000,
    forecastGa: 100_000,
    actualGa: 50_000,
    forecastNetProfit: 400_000,
    actualNetProfit: 200_000,
  })),
  projectBreakdown: [
    {
      countryCode: 'BJ',
      projectCode: 'BENIN-1',
      projectName: 'Huawei TE',
      customer: 'Huawei',
      sector: 'TE',
      sales: 8_000_000,
      cogsAndMisc: 4_000_000,
      grossProfit: 4_000_000,
      grossMarginPct: 50.0,
      shareOfSalesPct: 66.7,
    },
    {
      countryCode: 'BJ',
      projectCode: 'BENIN-2',
      projectName: 'Huawei NPO',
      customer: 'Huawei',
      sector: 'OPTIMIZATION',
      sales: 3_000_000,
      cogsAndMisc: 3_200_000,
      grossProfit: -200_000,
      grossMarginPct: -6.7,
      shareOfSalesPct: 25.0,
    },
  ],
  sectorBreakdown: [
    {
      name: 'TE',
      projectCount: 1,
      sales: 8_000_000,
      cogsAndMisc: 4_000_000,
      grossProfit: 4_000_000,
      grossMarginPct: 50.0,
      shareOfSalesPct: 66.7,
    },
  ],
  customerBreakdown: [
    {
      name: 'Huawei',
      projectCount: 2,
      sales: 11_000_000,
      cogsAndMisc: 7_200_000,
      grossProfit: 3_800_000,
      grossMarginPct: 34.5,
      shareOfSalesPct: 91.7,
    },
  ],
};

vi.mock('../lib/apiClient', async (importOriginal) => {
  const mod = await importOriginal<typeof import('../lib/apiClient')>();
  return {
    ...mod,
    apiRequest: vi.fn((path: string) => {
      if (path.includes('/reference/countries')) {
        return Promise.resolve([{ countryCode: 'BJ', name: 'Benin' }]);
      }
      return Promise.resolve(mockAnalysis);
    }),
  };
});

describe('FinancialAnalysisPage', () => {
  it('renders 6 executive KPIs, charts, and 3 analytical views with filtering', async () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <FinancialAnalysisPage />
      </QueryClientProvider>,
    );

    await waitFor(() => expect(screen.getByText('Core Net (Excl. Other Rev)')).toBeInTheDocument());

    expect(screen.getByText('4,200,000')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /12-month forecast versus actuals bar chart/i })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Export CSV/i })).toBeInTheDocument();

    // Switch chart metric
    fireEvent.click(screen.getByRole('button', { name: 'Gross Profit' }));

    // Switch to Project Profitability tab and filter by Sector
    fireEvent.click(screen.getByRole('tab', { name: /Project Profitability/i }));
    expect(screen.getByText('Huawei TE')).toBeInTheDocument();
    expect(screen.getByText('Huawei NPO')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Filter by sector'), { target: { value: 'TE' } });
    expect(screen.getByText('Huawei TE')).toBeInTheDocument();
    expect(screen.queryByText('Huawei NPO')).not.toBeInTheDocument();

    // Switch to By Sector & Customer tab
    fireEvent.click(screen.getByRole('tab', { name: /By Sector & Customer/i }));
    expect(screen.getByText('Performance by Sector')).toBeInTheDocument();
    expect(screen.getByText('Performance by Customer')).toBeInTheDocument();
  });
});
