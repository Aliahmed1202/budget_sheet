import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, Plus, Search, UserPlus } from 'lucide-react';
import { useState } from 'react';
import { useAuth } from '../../context/AuthContext';
import { apiRequest, ApiError } from '../../lib/apiClient';
import {
  ROLE_LABELS,
  type AuthProvider,
  type CountryStaffingRow,
  type PagedResult,
  type ReferenceCountry,
  type UserDetail,
  type UserKpiSummary,
  type UserRole,
  type UserStatus,
  type UserSummary,
} from '../../types/auth';
import {
  CreateUserModal,
  DeactivateUserModal,
  EditUserModal,
  UserDetailDrawer,
} from './UserModals';

export function UsersPage() {
  const { user: currentUser } = useAuth();
  const queryClient = useQueryClient();

  const isAdmin = currentUser?.role === 'SYSTEM_ADMIN';
  const managerCountry = currentUser?.countryCode ?? null;

  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState<string>('');
  const [countryFilter, setCountryFilter] = useState<string>(isAdmin ? '' : (managerCountry ?? ''));
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [providerFilter, setProviderFilter] = useState<string>('');

  const [toast, setToast] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState<{
    role?: UserRole;
    countryCode?: string;
  } | null>(null);
  const [editingUser, setEditingUser] = useState<UserSummary | null>(null);
  const [deactivatingUser, setDeactivatingUser] = useState<UserSummary | null>(null);
  const [selectedUserId, setSelectedUserId] = useState<string | null>(null);

  const queryParams = new URLSearchParams({
    page: String(page),
    pageSize: '20',
  });
  if (search.trim()) queryParams.set('search', search.trim());
  if (roleFilter) queryParams.set('role', roleFilter);
  if (countryFilter && isAdmin) queryParams.set('countryCode', countryFilter);
  if (statusFilter) queryParams.set('status', statusFilter);
  if (providerFilter) queryParams.set('authProvider', providerFilter);

  const usersQuery = useQuery({
    queryKey: ['users', page, search, roleFilter, countryFilter, statusFilter, providerFilter],
    queryFn: () => apiRequest<PagedResult<UserSummary>>(`/api/v1/users?${queryParams.toString()}`),
  });

  const kpisQuery = useQuery({
    queryKey: ['users', 'kpis'],
    queryFn: () => apiRequest<UserKpiSummary>('/api/v1/users/kpis'),
  });

  const matrixQuery = useQuery({
    queryKey: ['users', 'country-matrix'],
    queryFn: () => apiRequest<CountryStaffingRow[]>('/api/v1/users/country-matrix'),
    enabled: isAdmin,
  });

  const countriesQuery = useQuery({
    queryKey: ['reference', 'countries'],
    queryFn: () => apiRequest<ReferenceCountry[]>('/api/v1/reference/countries'),
  });

  const detailQuery = useQuery({
    queryKey: ['users', 'detail', selectedUserId],
    queryFn: () => apiRequest<UserDetail>(`/api/v1/users/${selectedUserId}`),
    enabled: Boolean(selectedUserId),
  });

  const invalidateAll = async () => {
    await queryClient.invalidateQueries({ queryKey: ['users'] });
  };

  const runRowAction = async (label: string, path: string) => {
    try {
      await apiRequest<void>(path, { method: 'POST' });
      setToast(`${label} completed.`);
      await invalidateAll();
    } catch (err) {
      setToast(err instanceof ApiError ? err.detail : `${label} failed.`);
    }
  };

  const handleExportCsv = async () => {
    const blob = await apiRequest<Blob>(`/api/v1/users/export.csv?${queryParams.toString()}`);
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'hammer-users.csv';
    a.click();
    URL.revokeObjectURL(url);
  };

  const allowedRoleFilters: UserRole[] = isAdmin
    ? ['HIGH_BOARD', 'COUNTRY_MANAGER', 'COUNTRY_FINANCE', 'COUNTRY_HR', 'SYSTEM_ADMIN']
    : ['COUNTRY_FINANCE', 'COUNTRY_HR'];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">User Management</h1>
          <p className="text-sm text-slate-600">
            {isAdmin
              ? 'Global RBAC user directory, Country Manager assignments, and session governance.'
              : `Manage Country Finance and Country HR users for ${managerCountry ?? 'your country'}.`}
          </p>
        </div>

        <div className="flex items-center gap-2">
          <button
            type="button"
            onClick={() => void handleExportCsv()}
            className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            <Download className="h-4 w-4" aria-hidden="true" />
            <span>Export CSV</span>
          </button>
          <button
            type="button"
            onClick={() => setShowCreate({})}
            className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-3.5 py-2 text-sm font-medium text-white hover:bg-indigo-700"
          >
            <Plus className="h-4 w-4" aria-hidden="true" />
            <span>Invite User</span>
          </button>
        </div>
      </div>

      {toast && (
        <div
          role="status"
          className="flex items-center justify-between rounded-lg border border-indigo-200 bg-indigo-50 px-4 py-2.5 text-sm text-indigo-800"
        >
          <span>{toast}</span>
          <button type="button" onClick={() => setToast(null)} className="text-xs underline">
            Dismiss
          </button>
        </div>
      )}

      {kpisQuery.data && (
        <section aria-label="User KPIs" className="grid grid-cols-2 gap-4 sm:grid-cols-5">
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Total Users</p>
            <p className="mt-1 text-2xl font-semibold">{kpisQuery.data.total}</p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Active</p>
            <p className="mt-1 text-2xl font-semibold text-emerald-600">{kpisQuery.data.active}</p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Invited</p>
            <p className="mt-1 text-2xl font-semibold text-indigo-600">{kpisQuery.data.invited}</p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Locked</p>
            <p className="mt-1 text-2xl font-semibold text-amber-600">{kpisQuery.data.locked}</p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">
              {isAdmin ? 'Countries Missing Manager' : 'Deactivated'}
            </p>
            <p className="mt-1 text-2xl font-semibold text-slate-700">
              {isAdmin
                ? kpisQuery.data.countriesMissingManager.length
                : kpisQuery.data.deactivated}
            </p>
          </div>
        </section>
      )}

      {isAdmin && matrixQuery.data && (
        <section
          aria-label="Country Managers Staffing Matrix"
          className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm"
        >
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Country Managers &amp; Staffing Matrix (11 Countries)
          </h2>
          <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
            {matrixQuery.data.map((row) => (
              <div
                key={row.countryCode}
                className="flex items-center justify-between rounded-lg border border-slate-200 p-3 text-xs"
              >
                <div>
                  <p className="font-semibold text-slate-900">
                    {row.countryCode} — {row.countryName}
                  </p>
                  <p className="mt-0.5 text-slate-500">
                    Mgr: {row.managerCount} &bull; Fin: {row.financeCount} &bull; HR: {row.hrCount}
                  </p>
                </div>
                {row.managerCount === 0 ? (
                  <button
                    type="button"
                    onClick={() =>
                      setShowCreate({ role: 'COUNTRY_MANAGER', countryCode: row.countryCode })
                    }
                    className="inline-flex items-center gap-1 rounded-md bg-indigo-50 px-2 py-1 font-medium text-indigo-700 hover:bg-indigo-100"
                  >
                    <UserPlus className="h-3.5 w-3.5" aria-hidden="true" />
                    <span>Assign Manager</span>
                  </button>
                ) : (
                  <span className="rounded-full bg-emerald-50 px-2 py-0.5 font-medium text-emerald-700">
                    Assigned
                  </span>
                )}
              </div>
            ))}
          </div>
        </section>
      )}

      <section className="rounded-xl border border-slate-200 bg-white shadow-sm">
        <div className="flex flex-wrap items-center gap-3 border-b border-slate-200 p-4">
          <div className="relative min-w-[220px] flex-1">
            <Search
              className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400"
              aria-hidden="true"
            />
            <input
              type="search"
              aria-label="Search users"
              placeholder="Search name or email..."
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              className="w-full rounded-lg border border-slate-300 py-1.5 pl-9 pr-3 text-sm"
            />
          </div>

          <select
            aria-label="Filter by role"
            value={roleFilter}
            onChange={(e) => {
              setRoleFilter(e.target.value);
              setPage(1);
            }}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
          >
            <option value="">All Roles</option>
            {allowedRoleFilters.map((r) => (
              <option key={r} value={r}>
                {ROLE_LABELS[r]}
              </option>
            ))}
          </select>

          <select
            aria-label="Filter by country"
            disabled={!isAdmin}
            value={countryFilter}
            onChange={(e) => {
              setCountryFilter(e.target.value);
              setPage(1);
            }}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm disabled:bg-slate-100"
          >
            {isAdmin && <option value="">All Countries</option>}
            {countriesQuery.data?.map((c) => (
              <option key={c.countryCode} value={c.countryCode}>
                {c.countryCode} — {c.name}
              </option>
            ))}
          </select>

          <select
            aria-label="Filter by status"
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value as UserStatus | '');
              setPage(1);
            }}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
          >
            <option value="">All Statuses</option>
            <option value="ACTIVE">Active</option>
            <option value="INVITED">Invited</option>
            <option value="LOCKED">Locked</option>
            <option value="DEACTIVATED">Deactivated</option>
          </select>

          <select
            aria-label="Filter by provider"
            value={providerFilter}
            onChange={(e) => {
              setProviderFilter(e.target.value as AuthProvider | '');
              setPage(1);
            }}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
          >
            <option value="">All Providers</option>
            <option value="LOCAL">Local</option>
            <option value="ENTRA">Entra ID</option>
          </select>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="bg-slate-50 text-xs uppercase text-slate-500">
              <tr>
                <th className="px-4 py-3">User</th>
                <th className="px-4 py-3">Role</th>
                <th className="px-4 py-3">Country</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3">Provider / MFA</th>
                <th className="px-4 py-3 text-right">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {usersQuery.isLoading && (
                <tr>
                  <td colSpan={6} className="px-4 py-8 text-center text-slate-500">
                    Loading users...
                  </td>
                </tr>
              )}
              {usersQuery.data?.items.length === 0 && (
                <tr>
                  <td colSpan={6} className="px-4 py-8 text-center text-slate-500">
                    No users match the selected filters.
                  </td>
                </tr>
              )}
              {usersQuery.data?.items.map((u) => (
                <tr key={u.id} className="hover:bg-slate-50">
                  <td className="px-4 py-3">
                    <button
                      type="button"
                      onClick={() => setSelectedUserId(u.id)}
                      className="text-left font-medium text-indigo-700 hover:underline"
                    >
                      {u.fullName}
                    </button>
                    <p className="text-xs text-slate-500">{u.email}</p>
                  </td>
                  <td className="px-4 py-3 text-xs font-medium text-slate-700">
                    {ROLE_LABELS[u.role]}
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-700">{u.countryCode ?? 'GLOBAL'}</td>
                  <td className="px-4 py-3">
                    <span className="inline-flex rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-700">
                      {u.status}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-600">
                    {u.authProvider} &bull; {u.mfaEnabled ? 'MFA On' : 'MFA Off'}
                  </td>
                  <td className="px-4 py-3 text-right text-xs">
                    <div className="inline-flex flex-wrap justify-end gap-1.5">
                      <button
                        type="button"
                        onClick={() => setEditingUser(u)}
                        className="rounded border border-slate-200 px-2 py-1 hover:bg-slate-100"
                      >
                        Edit
                      </button>
                      {u.status === 'LOCKED' && (
                        <button
                          type="button"
                          onClick={() => void runRowAction('Unlock', `/api/v1/users/${u.id}/unlock`)}
                          className="rounded border border-amber-200 px-2 py-1 text-amber-700 hover:bg-amber-50"
                        >
                          Unlock
                        </button>
                      )}
                      {u.status === 'DEACTIVATED' ? (
                        <button
                          type="button"
                          onClick={() =>
                            void runRowAction('Reactivate', `/api/v1/users/${u.id}/reactivate`)
                          }
                          className="rounded border border-emerald-200 px-2 py-1 text-emerald-700 hover:bg-emerald-50"
                        >
                          Reactivate
                        </button>
                      ) : (
                        <button
                          type="button"
                          onClick={() => setDeactivatingUser(u)}
                          className="rounded border border-rose-200 px-2 py-1 text-rose-700 hover:bg-rose-50"
                        >
                          Deactivate
                        </button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {showCreate && (
        <CreateUserModal
          isAdmin={isAdmin}
          managerCountryCode={managerCountry}
          countries={countriesQuery.data ?? []}
          initialRole={showCreate.role}
          initialCountryCode={showCreate.countryCode}
          onClose={() => setShowCreate(null)}
          onSubmit={async (payload) => {
            await apiRequest('/api/v1/users', {
              method: 'POST',
              body: JSON.stringify(payload),
            });
            setToast('User created successfully.');
            await invalidateAll();
          }}
        />
      )}

      {editingUser && (
        <EditUserModal
          user={editingUser}
          isAdmin={isAdmin}
          countries={countriesQuery.data ?? []}
          onClose={() => setEditingUser(null)}
          onSubmit={async (payload) => {
            await apiRequest(`/api/v1/users/${editingUser.id}`, {
              method: 'PUT',
              body: JSON.stringify(payload),
            });
            setToast('User updated.');
            await invalidateAll();
          }}
        />
      )}

      {deactivatingUser && (
        <DeactivateUserModal
          user={deactivatingUser}
          onClose={() => setDeactivatingUser(null)}
          onConfirm={async (reason) => {
            await apiRequest(`/api/v1/users/${deactivatingUser.id}/deactivate`, {
              method: 'POST',
              body: JSON.stringify({ reason }),
            });
            setToast('User deactivated.');
            await invalidateAll();
          }}
        />
      )}

      {selectedUserId && detailQuery.data && (
        <UserDetailDrawer detail={detailQuery.data} onClose={() => setSelectedUserId(null)} />
      )}
    </div>
  );
}
