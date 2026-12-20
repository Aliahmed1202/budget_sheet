import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { MonthlyCloseWorkbenchPage } from '../pages/finance/MonthlyCloseWorkbenchPage';
import type { CurrentUser } from '../types/auth';

const mockFinanceUser: CurrentUser = {
  id: 'fin-1',
  fullName: 'Benin Finance',
  email: 'fin.bj@hammer.example',
  role: 'COUNTRY_FINANCE',
  countryCode: 'BJ',
  mfaEnabled: false,
  mfaEnforced: false,
  mustChangePassword: false,
  permissions: ['close:read', 'close:write'],
};

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: mockFinanceUser,
    isLoading: false,
    login: vi.fn(),
    verifyMfa: vi.fn(),
    devQuickLogin: vi.fn(),
    logout: vi.fn(),
    logoutAll: vi.fn(),
    refreshUser: vi.fn(),
  }),
}));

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
    getAccessToken: () => 'mock-token',
    apiRequest: vi.fn().mockResolvedValue({
      id: 'mc-1',
      countryCode: 'BJ',
      countryName: 'Benin',
      currencyCode: 'XOF',
      fiscalYear: 2026,
      monthIndex: 1,
      status: 'OPEN',
      lastErpSyncAtUtc: null,
      lastQbSyncAtUtc: null,
      submittedBy: null,
      submittedAtUtc: null,
      reviewedBy: null,
      reviewedAtUtc: null,
      reviewComments: null,
      openErrorCount: 1,
      openWarningCount: 0,
      actuals: [],
      exceptions: [
        {
          id: 'ex-1',
          sourceType: 'ERP_QB_MISMATCH',
          severity: 'ERROR',
          status: 'OPEN',
          projectCode: null,
          qbAccountCode: '20201',
          description: 'ERP vs QuickBooks mismatch for SALES',
          sourceValue: 1000,
          targetValue: 900,
          resolutionNote: null,
          resolvedBy: null,
          resolvedAtUtc: null,
          createdAtUtc: '2026-02-01T00:00:00Z',
        },
      ],
      adjustments: [],
      varianceSummary: [
        {
          category: 'SALES',
          forecastLocal: 100_000,
          actualLocal: 110_000,
          varianceLocal: 10_000,
          variancePct: 0.1,
        },
      ],
      projects: [],
    }),
  };
});

describe('MonthlyCloseWorkbenchPage', () => {
  it('enforces BR-21 submit gate when open errors exist and BR-22 lock guard on adjustments', async () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <MonthlyCloseWorkbenchPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/BR-21 Reconciliation Gate/i)).toBeInTheDocument();
    const submitBtn = screen.getByRole('button', { name: /Submit Monthly Close/i });
    expect(submitBtn).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: /Reconciliation Exceptions/i }));
    expect(screen.getByText(/ERP vs QuickBooks mismatch for SALES/i)).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Post-Close Adjustments/i }));
    expect(screen.getByText(/only permitted on/i)).toBeInTheDocument();
  });
});
