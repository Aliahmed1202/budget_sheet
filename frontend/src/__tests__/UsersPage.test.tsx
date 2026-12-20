import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { UsersPage } from '../pages/users/UsersPage';
import type { CurrentUser } from '../types/auth';

let mockCurrentUser: CurrentUser = {
  id: 'admin-1',
  fullName: 'Root Admin',
  email: 'admin@hammer.example',
  role: 'SYSTEM_ADMIN',
  countryCode: null,
  mfaEnabled: true,
  mfaEnforced: true,
  mustChangePassword: false,
  permissions: ['users:manage:all'],
};

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: mockCurrentUser,
    isLoading: false,
    login: vi.fn(),
    verifyMfa: vi.fn(),
    devQuickLogin: vi.fn(),
    logout: vi.fn(),
    logoutAll: vi.fn(),
    refreshUser: vi.fn(),
  }),
}));

function stubApiFetch() {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockImplementation(async (input: RequestInfo | URL) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/users/kpis')) {
        return {
          ok: true,
          status: 200,
          headers: new Headers({ 'content-type': 'application/json' }),
          json: async () => ({
            total: 2,
            active: 2,
            invited: 0,
            locked: 0,
            deactivated: 0,
            byRole: {},
            byCountry: {},
            countriesMissingManager: ['SN'],
          }),
        };
      }
      if (url.includes('/api/v1/users/country-matrix')) {
        return {
          ok: true,
          status: 200,
          headers: new Headers({ 'content-type': 'application/json' }),
          json: async () => [
            {
              countryCode: 'BJ',
              countryName: 'Benin',
              managerCount: 1,
              financeCount: 1,
              hrCount: 1,
              activeManagerId: 'm-1',
              activeManagerName: 'Benin Manager',
            },
            {
              countryCode: 'SN',
              countryName: 'Senegal',
              managerCount: 0,
              financeCount: 0,
              hrCount: 0,
              activeManagerId: null,
              activeManagerName: null,
            },
          ],
        };
      }
      if (url.includes('/api/v1/reference/countries')) {
        return {
          ok: true,
          status: 200,
          headers: new Headers({ 'content-type': 'application/json' }),
          json: async () => [
            {
              countryCode: 'BJ',
              name: 'Benin',
              currencyCode: 'XOF',
              currencyDecimals: 0,
              isActive: true,
            },
          ],
        };
      }
      return {
        ok: true,
        status: 200,
        headers: new Headers({ 'content-type': 'application/json' }),
        json: async () => ({
          items: [
            {
              id: 'u-1',
              fullName: 'Benin Finance',
              email: 'fin.bj@hammer.example',
              role: 'COUNTRY_FINANCE',
              countryCode: 'BJ',
              status: 'ACTIVE',
              authProvider: 'LOCAL',
              mfaEnabled: false,
              mfaEnforced: false,
              lastLoginAtUtc: null,
              createdAtUtc: '2026-12-19T10:00:00Z',
              rowVersionBase64: 'AAAA',
            },
          ],
          totalCount: 1,
          page: 1,
          pageSize: 20,
        }),
      };
    }),
  );
}

describe('UsersPage', () => {
  it('shows Country Managers matrix for System Admin', async () => {
    mockCurrentUser = { ...mockCurrentUser, role: 'SYSTEM_ADMIN', countryCode: null };
    stubApiFetch();

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <UsersPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(
      await screen.findByText(/Country Managers & Staffing Matrix/i),
    ).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Assign Manager/i })).toBeInTheDocument();
  });

  it('scopes Country Manager to own country Finance/HR only', async () => {
    mockCurrentUser = { ...mockCurrentUser, role: 'COUNTRY_MANAGER', countryCode: 'BJ' };
    stubApiFetch();

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={queryClient}>
        <MemoryRouter>
          <UsersPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(
      await screen.findByText(/Manage Country Finance and Country HR users for BJ/i),
    ).toBeInTheDocument();
    expect(screen.queryByText(/Country Managers & Staffing Matrix/i)).not.toBeInTheDocument();
    expect(screen.getByLabelText('Filter by country')).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: /Invite User/i }));
    const roleSelect = screen.getByLabelText('Role') as HTMLSelectElement;
    const optionValues = Array.from(roleSelect.options).map((o) => o.value);
    expect(optionValues).toEqual(['COUNTRY_FINANCE', 'COUNTRY_HR']);
  });
});
