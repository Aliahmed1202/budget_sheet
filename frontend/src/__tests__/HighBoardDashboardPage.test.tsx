import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { HighBoardDashboardPage } from '../pages/board/HighBoardDashboardPage';

vi.mock('../lib/apiClient', () => {
  class MockApiError extends Error {
    status: number;
    constructor(status: number, message: string) {
      super(message);
      this.status = status;
    }
  }
  return {
    ApiError: MockApiError,
    apiRequest: vi.fn().mockResolvedValue({
      fiscalYear: 2026,
      totalSalesUsd: 5_200_000,
      totalCogsUsd: 3_100_000,
      totalGrossProfitUsd: 2_100_000,
      totalGaUsd: 650_000,
      totalNetProfitUsd: 1_450_000,
      consolidatedGrossMarginPct: 0.4038,
      consolidatedNetMarginPct: 0.2788,
      monthlySalesUsd: new Array(12).fill(433_333),
      monthlyCogsUsd: new Array(12).fill(258_333),
      monthlyGaUsd: new Array(12).fill(54_166),
      monthlyNetProfitUsd: new Array(12).fill(120_833),
      countries: [
        {
          countryCode: 'BJ',
          countryName: 'Benin',
          currencyCode: 'XOF',
          fxRateToUsd: 605,
          forecastId: 'fc-bj',
          forecastStatus: 'APPROVED_LOCKED',
          forecastVersion: 1,
          salesUsd: 4_500_000,
          cogsUsd: 2_700_000,
          grossProfitUsd: 1_800_000,
          gaUsd: 550_000,
          netProfitUsd: 1_250_000,
          grossMarginPct: 0.4,
          netMarginPct: 0.277,
          pendingChangeRequests: 1,
          pendingMonthlyCloses: 0,
          openReconciliationErrors: 0,
        },
      ],
    }),
  };
});

describe('HighBoardDashboardPage', () => {
  it('renders consolidated USD KPIs and country portfolio table', async () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <HighBoardDashboardPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/High Board Consolidated Portfolio/i)).toBeInTheDocument();
    expect(screen.getByText('$5,200,000')).toBeInTheDocument();
    expect(screen.getByText('Benin (BJ)')).toBeInTheDocument();
    expect(screen.getByText(/Approvals Queue \(1\)/i)).toBeInTheDocument();
    const viewLink = screen.getByRole('link', { name: /View Forecast/i });
    expect(viewLink).toHaveAttribute('href', '/manager/forecast?country=BJ&year=2026');
  });
});
