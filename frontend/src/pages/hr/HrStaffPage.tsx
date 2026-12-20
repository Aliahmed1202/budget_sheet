import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Lock, Save, Trash2, Users } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { DataEntryToolbar } from '../../components/ingestion/DataEntryToolbar';
import { useAuth } from '../../context/AuthContext';
import { ApiError, apiRequest } from '../../lib/apiClient';

type AllocationType = 'UNASSIGNED' | 'PROJECT' | 'GA';

interface HrStaffLineDto {
  id: string;
  employeeId: string;
  fullName: string;
  position: string;
  allocationType: AllocationType;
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
  monthlyCostLocal: number;
  annualCostLocal: number;
}

interface HrStaffWorkspaceDto {
  forecastId: string;
  countryCode: string;
  countryName: string;
  currencyCode: string;
  fiscalYear: number;
  forecastStatus: string;
  forecastVersion: number;
  totalHeadcount: number;
  unassignedCount: number;
  assignedCount: number;
  totalAnnualPayrollLocal: number;
  staff: HrStaffLineDto[];
}

interface EditableHrStaffRow {
  clientKey: string;
  id: string | null;
  employeeId: string;
  fullName: string;
  position: string;
  allocationType: AllocationType;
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
}

type FilterMode = 'ALL' | 'UNASSIGNED' | 'ASSIGNED';

function toEditable(line: HrStaffLineDto): EditableHrStaffRow {
  return {
    clientKey: line.id,
    id: line.id,
    employeeId: line.employeeId,
    fullName: line.fullName,
    position: line.position,
    allocationType: line.allocationType,
    startMonth: line.startMonth,
    endMonth: line.endMonth,
    netSalaryLocal: line.netSalaryLocal,
    salaryTaxLocal: line.salaryTaxLocal,
    socInsEmpLocal: line.socInsEmpLocal,
    socInsCoLocal: line.socInsCoLocal,
    trainingAmountLocal: line.trainingAmountLocal,
    trainingMonth: line.trainingMonth,
    coursesAmountLocal: line.coursesAmountLocal,
    coursesMonth: line.coursesMonth,
  };
}

function computeRowMonthly(r: EditableHrStaffRow): number {
  return r.netSalaryLocal + r.salaryTaxLocal + r.socInsEmpLocal + r.socInsCoLocal;
}

function computeRowAnnual(r: EditableHrStaffRow): number {
  const months = Math.max(0, r.endMonth - r.startMonth + 1);
  return computeRowMonthly(r) * months + r.trainingAmountLocal + r.coursesAmountLocal;
}

export function HrStaffPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const countryCode = user?.countryCode ?? 'BJ';
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [filterMode, setFilterMode] = useState<FilterMode>('ALL');
  const [search, setSearch] = useState('');
  const [rows, setRows] = useState<EditableHrStaffRow[]>([]);
  const [dirty, setDirty] = useState(false);
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const queryKey = ['hr-staff', countryCode, fiscalYear];
  const { data, isLoading, error } = useQuery({
    queryKey,
    queryFn: () => apiRequest<HrStaffWorkspaceDto>(`/api/v1/hr/${countryCode}/${fiscalYear}/staff`),
  });

  useEffect(() => {
    if (data && !dirty) {
      setRows(data.staff.map(toEditable));
    }
  }, [data, dirty]);

  const saveMutation = useMutation({
    mutationFn: (payload: EditableHrStaffRow[]) =>
      apiRequest<HrStaffWorkspaceDto>(`/api/v1/hr/${countryCode}/${fiscalYear}/staff`, {
        method: 'PUT',
        body: JSON.stringify({
          staff: payload.map((r) => ({
            id: r.id,
            employeeId: r.employeeId,
            fullName: r.fullName,
            position: r.position,
            startMonth: r.startMonth,
            endMonth: r.endMonth,
            netSalaryLocal: r.netSalaryLocal,
            salaryTaxLocal: r.salaryTaxLocal,
            socInsEmpLocal: r.socInsEmpLocal,
            socInsCoLocal: r.socInsCoLocal,
            trainingAmountLocal: r.trainingAmountLocal,
            trainingMonth: r.trainingMonth,
            coursesAmountLocal: r.coursesAmountLocal,
            coursesMonth: r.coursesMonth,
          })),
        }),
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKey, updated);
      setRows(updated.staff.map(toEditable));
      setDirty(false);
      setBanner({ type: 'success', text: 'HR staff salaries saved successfully.' });
    },
    onError: (err) => {
      const msg = err instanceof ApiError ? err.message : 'Failed to save HR staff roster.';
      setBanner({ type: 'error', text: msg });
    },
  });

  const isLocked = data?.forecastStatus === 'APPROVED_LOCKED';

  const filteredRows = useMemo(() => {
    const q = search.trim().toLowerCase();
    return rows.filter((r) => {
      if (filterMode === 'UNASSIGNED' && r.allocationType !== 'UNASSIGNED') return false;
      if (filterMode === 'ASSIGNED' && r.allocationType === 'UNASSIGNED') return false;
      if (q) {
        return (
          r.fullName.toLowerCase().includes(q) ||
          r.position.toLowerCase().includes(q) ||
          r.employeeId.toLowerCase().includes(q)
        );
      }
      return true;
    });
  }, [rows, filterMode, search]);

  const liveTotalAnnual = useMemo(() => rows.reduce((sum, r) => sum + computeRowAnnual(r), 0), [rows]);
  const liveUnassigned = useMemo(
    () => rows.filter((r) => r.allocationType === 'UNASSIGNED').length,
    [rows],
  );
  const liveAssigned = rows.length - liveUnassigned;

  function updateRow(clientKey: string, patch: Partial<EditableHrStaffRow>) {
    setDirty(true);
    setBanner(null);
    setRows((prev) => prev.map((r) => (r.clientKey === clientKey ? { ...r, ...patch } : r)));
  }

  function addBlankRow() {
    setDirty(true);
    setBanner(null);
    setRows((prev) => [
      {
        clientKey: `new-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
        id: null,
        employeeId: '',
        fullName: '',
        position: '',
        allocationType: 'UNASSIGNED',
        startMonth: 1,
        endMonth: 12,
        netSalaryLocal: 0,
        salaryTaxLocal: 0,
        socInsEmpLocal: 0,
        socInsCoLocal: 0,
        trainingAmountLocal: 0,
        trainingMonth: 1,
        coursesAmountLocal: 0,
        coursesMonth: 1,
      },
      ...prev,
    ]);
  }

  function removeRow(clientKey: string) {
    setDirty(true);
    setBanner(null);
    setRows((prev) => prev.filter((r) => r.clientKey !== clientKey));
  }

  if (isLoading) {
    return <div className="p-6 text-sm text-slate-600">Loading HR Staff workspace...</div>;
  }

  if (error || !data) {
    return (
      <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">
        {error instanceof ApiError ? error.message : 'Unable to load HR Staff workspace.'}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <Users className="h-6 w-6 text-indigo-600" />
            Country HR Staff &amp; Salaries — {data.countryName} ({data.countryCode})
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Manage employee compensation, start/end months, and training budgets. Project &amp; G&amp;A
            allocations are managed separately by the Country Manager.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <label htmlFor="hr-fiscal-year" className="text-sm font-medium text-slate-700">
            Fiscal Year
          </label>
          <select
            id="hr-fiscal-year"
            value={fiscalYear}
            onChange={(e) => {
              setDirty(false);
              setBanner(null);
              setFiscalYear(Number(e.target.value));
            }}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-900"
          >
            <option value={2026}>2026</option>
            <option value={2027}>2027</option>
          </select>

          <button
            type="button"
            disabled={isLocked || !dirty || saveMutation.isPending}
            onClick={() => saveMutation.mutate(rows)}
            className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            <Save className="h-4 w-4" />
            {saveMutation.isPending ? 'Saving...' : 'Save Staff Changes'}
          </button>
        </div>
      </div>

      {isLocked && (
        <div className="flex items-center gap-2 rounded-lg border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          <Lock className="h-4 w-4 shrink-0" />
          Forecast v{data.forecastVersion} is APPROVED_LOCKED. Staff salaries are read-only.
        </div>
      )}

      {banner && (
        <div
          className={`rounded-lg border px-4 py-3 text-sm ${
            banner.type === 'success'
              ? 'border-emerald-200 bg-emerald-50 text-emerald-800'
              : 'border-rose-200 bg-rose-50 text-rose-800'
          }`}
        >
          {banner.text}
        </div>
      )}

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500">Total Headcount</p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">{rows.length}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase tracking-wide text-amber-600">
            Pending Assignment
          </p>
          <p className="mt-1 text-2xl font-semibold text-amber-700">{liveUnassigned}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase tracking-wide text-emerald-600">Assigned</p>
          <p className="mt-1 text-2xl font-semibold text-emerald-700">{liveAssigned}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500">
            Total Annual Payroll ({data.currencyCode})
          </p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">
            {liveTotalAnnual.toLocaleString('en-US', { maximumFractionDigits: 0 })}
          </p>
        </div>
      </div>

      <DataEntryToolbar
        datasetName="HR_STAFF"
        countryCode={countryCode}
        fiscalYear={fiscalYear}
        canEdit={!isLocked}
        addLabel="+ Add Staff Member"
        onAddClick={addBlankRow}
        onImported={() => {
          setDirty(false);
          void queryClient.invalidateQueries({ queryKey });
        }}
      />

      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
        <div className="flex items-center gap-2">
          {(['ALL', 'UNASSIGNED', 'ASSIGNED'] as FilterMode[]).map((mode) => (
            <button
              key={mode}
              type="button"
              onClick={() => setFilterMode(mode)}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium ${
                filterMode === mode
                  ? 'bg-indigo-600 text-white'
                  : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
              }`}
            >
              {mode === 'ALL'
                ? 'All Staff'
                : mode === 'UNASSIGNED'
                  ? 'Pending Assignment'
                  : 'Assigned'}
            </button>
          ))}
        </div>

        <div className="flex items-center gap-2">
          <label htmlFor="hr-staff-search" className="text-xs font-medium text-slate-600">
            Search
          </label>
          <input
            id="hr-staff-search"
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Name, position, or ID..."
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm text-slate-900"
          />
        </div>
      </div>

      <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white shadow-sm">
        <table className="min-w-full divide-y divide-slate-200 text-xs">
          <thead className="bg-slate-50 text-left font-semibold uppercase tracking-wide text-slate-600">
            <tr>
              <th className="px-3 py-2.5">Emp ID</th>
              <th className="px-3 py-2.5">Full Name</th>
              <th className="px-3 py-2.5">Position</th>
              <th className="px-3 py-2.5">Status</th>
              <th className="px-2 py-2.5">Start M</th>
              <th className="px-2 py-2.5">End M</th>
              <th className="px-2 py-2.5">Net Salary</th>
              <th className="px-2 py-2.5">Salary Tax</th>
              <th className="px-2 py-2.5">Soc Ins Emp</th>
              <th className="px-2 py-2.5">Soc Ins Co</th>
              <th className="px-2 py-2.5">Training</th>
              <th className="px-2 py-2.5">Tr. M</th>
              <th className="px-2 py-2.5">Courses</th>
              <th className="px-2 py-2.5">Co. M</th>
              <th className="px-3 py-2.5 text-right">Monthly</th>
              <th className="px-3 py-2.5 text-right">Annual</th>
              <th className="px-2 py-2.5" aria-label="Actions" />
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {filteredRows.map((row) => (
              <tr key={row.clientKey} className="hover:bg-slate-50">
                <td className="px-2 py-1.5">
                  <input
                    aria-label="Employee ID"
                    disabled={isLocked}
                    value={row.employeeId}
                    onChange={(e) => updateRow(row.clientKey, { employeeId: e.target.value })}
                    className="w-20 rounded border border-slate-200 px-2 py-1 text-slate-900"
                  />
                </td>
                <td className="px-2 py-1.5">
                  <input
                    aria-label="Full Name"
                    disabled={isLocked}
                    value={row.fullName}
                    onChange={(e) => updateRow(row.clientKey, { fullName: e.target.value })}
                    className="w-36 rounded border border-slate-200 px-2 py-1 text-slate-900"
                  />
                </td>
                <td className="px-2 py-1.5">
                  <input
                    aria-label="Position"
                    disabled={isLocked}
                    value={row.position}
                    onChange={(e) => updateRow(row.clientKey, { position: e.target.value })}
                    className="w-32 rounded border border-slate-200 px-2 py-1 text-slate-900"
                  />
                </td>
                <td className="px-3 py-1.5">
                  <span
                    className={`inline-flex rounded-full px-2 py-0.5 text-[11px] font-medium ${
                      row.allocationType === 'UNASSIGNED'
                        ? 'bg-amber-100 text-amber-800'
                        : 'bg-emerald-100 text-emerald-800'
                    }`}
                  >
                    {row.allocationType}
                  </span>
                </td>
                <td className="px-1.5 py-1.5">
                  <input
                    aria-label="Start Month"
                    type="number"
                    min={1}
                    max={12}
                    disabled={isLocked}
                    value={row.startMonth}
                    onChange={(e) => updateRow(row.clientKey, { startMonth: Number(e.target.value) })}
                    className="w-12 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <input
                    aria-label="End Month"
                    type="number"
                    min={1}
                    max={12}
                    disabled={isLocked}
                    value={row.endMonth}
                    onChange={(e) => updateRow(row.clientKey, { endMonth: Number(e.target.value) })}
                    className="w-12 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Net Salary"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.netSalaryLocal}
                    onChange={(val) => updateRow(row.clientKey, { netSalaryLocal: val })}
                    className="w-24 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Salary Tax"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.salaryTaxLocal}
                    onChange={(val) => updateRow(row.clientKey, { salaryTaxLocal: val })}
                    className="w-20 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Social Insurance Employee"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.socInsEmpLocal}
                    onChange={(val) => updateRow(row.clientKey, { socInsEmpLocal: val })}
                    className="w-20 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Social Insurance Company"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.socInsCoLocal}
                    onChange={(val) => updateRow(row.clientKey, { socInsCoLocal: val })}
                    className="w-20 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Training Amount"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.trainingAmountLocal}
                    onChange={(val) => updateRow(row.clientKey, { trainingAmountLocal: val })}
                    className="w-20 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <input
                    aria-label="Training Month"
                    type="number"
                    min={1}
                    max={12}
                    disabled={isLocked}
                    value={row.trainingMonth}
                    onChange={(e) =>
                      updateRow(row.clientKey, { trainingMonth: Number(e.target.value) })
                    }
                    className="w-12 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <FormattedNumberInput
                    aria-label="Courses Amount"
                    min={0}
                    maxDecimals={2}
                    disabled={isLocked}
                    value={row.coursesAmountLocal}
                    onChange={(val) => updateRow(row.clientKey, { coursesAmountLocal: val })}
                    className="w-20 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-1.5 py-1.5">
                  <input
                    aria-label="Courses Month"
                    type="number"
                    min={1}
                    max={12}
                    disabled={isLocked}
                    value={row.coursesMonth}
                    onChange={(e) =>
                      updateRow(row.clientKey, { coursesMonth: Number(e.target.value) })
                    }
                    className="w-12 rounded border border-slate-200 px-1.5 py-1 text-right"
                  />
                </td>
                <td className="px-3 py-1.5 text-right font-medium text-slate-800">
                  {computeRowMonthly(row).toLocaleString('en-US', { maximumFractionDigits: 0 })}
                </td>
                <td className="px-3 py-1.5 text-right font-semibold text-slate-900">
                  {computeRowAnnual(row).toLocaleString('en-US', { maximumFractionDigits: 0 })}
                </td>
                <td className="px-2 py-1.5 text-right">
                  {!isLocked && (
                    <button
                      type="button"
                      aria-label={`Remove ${row.fullName || 'row'}`}
                      onClick={() => removeRow(row.clientKey)}
                      className="rounded p-1 text-slate-400 hover:bg-rose-50 hover:text-rose-600"
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  )}
                </td>
              </tr>
            ))}
            {filteredRows.length === 0 && (
              <tr>
                <td colSpan={17} className="px-4 py-8 text-center text-sm text-slate-500">
                  No staff lines match the current filter.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
