import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { HrStaffPage } from '../pages/hr/HrStaffPage';
import type { CurrentUser } from '../types/auth';

const mockHrUser: CurrentUser = {
  id: 'hr-1',
  fullName: 'Benin HR',
  email: 'hr.bj@hammer.example',
  role: 'COUNTRY_HR',
  countryCode: 'BJ',
  mfaEnabled: false,
  mfaEnforced: false,
  mustChangePassword: false,
  permissions: ['hr:read', 'hr:write'],
};

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: mockHrUser,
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
      forecastId: 'fc-1',
      countryCode: 'BJ',
      countryName: 'Benin',
      currencyCode: 'XOF',
      fiscalYear: 2026,
      forecastStatus: 'DRAFT',
      forecastVersion: 1,
      totalHeadcount: 2,
      unassignedCount: 1,
      assignedCount: 1,
      totalAnnualPayrollLocal: 3_600_000,
      staff: [
        {
          id: 's-1',
          employeeId: 'EMP-01',
          fullName: 'Jean Dossou',
          position: 'Field Tech',
          allocationType: 'UNASSIGNED',
          startMonth: 1,
          endMonth: 12,
          netSalaryLocal: 100_000,
          salaryTaxLocal: 10_000,
          socInsEmpLocal: 5_000,
          socInsCoLocal: 15_000,
          trainingAmountLocal: 0,
          trainingMonth: 1,
          coursesAmountLocal: 0,
          coursesMonth: 1,
          monthlyCostLocal: 130_000,
          annualCostLocal: 1_560_000,
        },
        {
          id: 's-2',
          employeeId: 'EMP-02',
          fullName: 'Marie Mensah',
          position: 'Project Lead',
          allocationType: 'PROJECT',
          startMonth: 1,
          endMonth: 12,
          netSalaryLocal: 150_000,
          salaryTaxLocal: 15_000,
          socInsEmpLocal: 5_000,
          socInsCoLocal: 0,
          trainingAmountLocal: 0,
          trainingMonth: 1,
          coursesAmountLocal: 0,
          coursesMonth: 1,
          monthlyCostLocal: 170_000,
          annualCostLocal: 2_040_000,
        },
      ],
    }),
  };
});

describe('HrStaffPage', () => {
  it('renders KPI strip, filters Pending Assignment, and omits Project/G&A selectors (BR-07)', async () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });

    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <HrStaffPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(await screen.findByDisplayValue('Jean Dossou')).toBeInTheDocument();
    expect(screen.getByDisplayValue('Marie Mensah')).toBeInTheDocument();
    expect(screen.getByText('Total Headcount')).toBeInTheDocument();
    expect(screen.getAllByText('Pending Assignment').length).toBeGreaterThan(0);

    // BR-07: No Project or G&A assignment control in HR UI
    expect(screen.queryByLabelText(/Project/i)).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/G&A/i)).not.toBeInTheDocument();

    // Filter to Pending Assignment
    const filterButtons = screen.getAllByRole('button', { name: 'Pending Assignment' });
    fireEvent.click(filterButtons[0]);
    expect(screen.getByDisplayValue('Jean Dossou')).toBeInTheDocument();
    expect(screen.queryByDisplayValue('Marie Mensah')).not.toBeInTheDocument();
  });
});
