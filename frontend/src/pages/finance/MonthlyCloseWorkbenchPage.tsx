import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  FileSpreadsheet,
  Lock,
  RefreshCw,
  Save,
  Send,
  Trash2,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { DataEntryToolbar } from '../../components/ingestion/DataEntryToolbar';
import { useAuth } from '../../context/AuthContext';
import { ApiError, apiRequest } from '../../lib/apiClient';
import { MONTHS } from '../../types/forecast';

type MonthlyCloseStatus = 'OPEN' | 'SUBMITTED' | 'RETURNED' | 'APPROVED_LOCKED';
type ActualsSourceSystem = 'ERP' | 'QUICKBOOKS' | 'CSV_FALLBACK';
type FinancialMetricCategory =
  | 'SALES'
  | 'COGS_RESOURCES'
  | 'COGS_SUBCO'
  | 'COGS_MATERIALS'
  | 'COGS_OTHER'
  | 'COGS_MISC'
  | 'GA'
  | 'OTHER_OPEX';

interface ActualsRecordDto {
  id: string;
  projectId: string | null;
  projectCode: string | null;
  sourceSystem: ActualsSourceSystem;
  qbAccountCode: string;
  metricCategory: FinancialMetricCategory;
  amountLocal: number;
  externalReference: string | null;
  source: string;
}

interface ReconciliationExceptionDto {
  id: string;
  sourceType: string;
  severity: 'WARNING' | 'ERROR';
  status: 'OPEN' | 'RESOLVED' | 'REJECTED';
  projectCode: string | null;
  qbAccountCode: string | null;
  description: string;
  sourceValue: number | null;
  targetValue: number | null;
  resolutionNote: string | null;
  resolvedBy: string | null;
  resolvedAtUtc: string | null;
  createdAtUtc: string;
}

interface PostCloseAdjustmentDto {
  id: string;
  projectId: string | null;
  projectCode: string | null;
  qbAccountCode: string;
  metricCategory: FinancialMetricCategory;
  amountDeltaLocal: number;
  reason: string;
  status: 'PENDING' | 'APPROVED_NEXT_PERIOD' | 'REJECTED';
  submittedBy: string;
  submittedAtUtc: string;
  reviewedBy: string | null;
  reviewedAtUtc: string | null;
  reviewComments: string | null;
}

interface VarianceRowDto {
  category: FinancialMetricCategory;
  forecastLocal: number;
  actualLocal: number;
  varianceLocal: number;
  variancePct: number | null;
}

interface ProjectRefDto {
  id: string;
  code: string;
  name: string;
}

interface MonthlyCloseWorkspaceDto {
  id: string;
  countryCode: string;
  countryName: string;
  currencyCode: string;
  fiscalYear: number;
  monthIndex: number;
  status: MonthlyCloseStatus;
  lastErpSyncAtUtc: string | null;
  lastQbSyncAtUtc: string | null;
  submittedBy: string | null;
  submittedAtUtc: string | null;
  reviewedBy: string | null;
  reviewedAtUtc: string | null;
  reviewComments: string | null;
  openErrorCount: number;
  openWarningCount: number;
  actuals: ActualsRecordDto[];
  exceptions: ReconciliationExceptionDto[];
  adjustments: PostCloseAdjustmentDto[];
  varianceSummary: VarianceRowDto[];
  projects: ProjectRefDto[];
}

interface EditableActualRow {
  clientKey: string;
  id: string | null;
  projectId: string | null;
  sourceSystem: ActualsSourceSystem;
  qbAccountCode: string;
  metricCategory: FinancialMetricCategory;
  amountLocal: number;
  externalReference: string;
}

const CATEGORIES: FinancialMetricCategory[] = [
  'SALES',
  'COGS_RESOURCES',
  'COGS_SUBCO',
  'COGS_MATERIALS',
  'COGS_OTHER',
  'COGS_MISC',
  'GA',
  'OTHER_OPEX',
];

type WorkbenchTab = 'actuals' | 'exceptions' | 'adjustments';

export function MonthlyCloseWorkbenchPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const countryCode = user?.countryCode ?? 'BJ';
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [monthIndex, setMonthIndex] = useState(1);
  const [activeTab, setActiveTab] = useState<WorkbenchTab>('actuals');
  const [rows, setRows] = useState<EditableActualRow[]>([]);
  const [dirty, setDirty] = useState(false);
  const [resolutionNotes, setResolutionNotes] = useState<Record<string, string>>({});
  const [adjProjectId, setAdjProjectId] = useState<string>('');
  const [adjQbCode, setAdjQbCode] = useState('20201');
  const [adjCategory, setAdjCategory] = useState<FinancialMetricCategory>('GA');
  const [adjDelta, setAdjDelta] = useState<number>(0);
  const [adjReason, setAdjReason] = useState('');
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const queryKey = ['monthly-close', countryCode, fiscalYear, monthIndex];
  const { data, isLoading, error } = useQuery({
    queryKey,
    queryFn: () =>
      apiRequest<MonthlyCloseWorkspaceDto>(
        `/api/v1/monthly-close/${countryCode}/${fiscalYear}/${monthIndex}`,
      ),
  });

  useEffect(() => {
    if (data && !dirty) {
      setRows(
        data.actuals.map((a) => ({
          clientKey: a.id,
          id: a.id,
          projectId: a.projectId,
          sourceSystem: a.sourceSystem,
          qbAccountCode: a.qbAccountCode,
          metricCategory: a.metricCategory,
          amountLocal: a.amountLocal,
          externalReference: a.externalReference ?? '',
        })),
      );
    }
  }, [data, dirty]);

  const saveMutation = useMutation({
    mutationFn: () =>
      apiRequest<MonthlyCloseWorkspaceDto>(`/api/v1/monthly-close/${data!.id}/actuals`, {
        method: 'PUT',
        body: JSON.stringify({
          actuals: rows.map((r) => ({
            id: r.id,
            projectId: r.projectId || null,
            sourceSystem: r.sourceSystem,
            qbAccountCode: r.qbAccountCode,
            metricCategory: r.metricCategory,
            amountLocal: r.amountLocal,
            externalReference: r.externalReference || null,
          })),
        }),
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKey, updated);
      setDirty(false);
      setBanner({ type: 'success', text: 'Monthly actuals saved.' });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to save actuals.',
      });
    },
  });

  const reconcileMutation = useMutation({
    mutationFn: () =>
      apiRequest<MonthlyCloseWorkspaceDto>(`/api/v1/monthly-close/${data!.id}/reconcile`, {
        method: 'POST',
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKey, updated);
      setBanner({
        type: 'success',
        text: `Reconciliation complete (${updated.openErrorCount} open errors).`,
      });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to run reconciliation.',
      });
    },
  });

  const resolveMutation = useMutation({
    mutationFn: ({
      exceptionId,
      status,
      resolutionNote,
    }: {
      exceptionId: string;
      status: 'RESOLVED' | 'REJECTED';
      resolutionNote: string;
    }) =>
      apiRequest(`/api/v1/monthly-close/exceptions/${exceptionId}/resolve`, {
        method: 'POST',
        body: JSON.stringify({ status, resolutionNote }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: 'Exception updated.' });
      void queryClient.invalidateQueries({ queryKey });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to resolve exception.',
      });
    },
  });

  const submitMutation = useMutation({
    mutationFn: () =>
      apiRequest<MonthlyCloseWorkspaceDto>(`/api/v1/monthly-close/${data!.id}/submit`, {
        method: 'POST',
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKey, updated);
      setBanner({ type: 'success', text: 'Monthly Close submitted to High Board.' });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to submit Monthly Close.',
      });
    },
  });

  const adjustmentMutation = useMutation({
    mutationFn: () =>
      apiRequest<PostCloseAdjustmentDto>(`/api/v1/monthly-close/${data!.id}/adjustments`, {
        method: 'POST',
        body: JSON.stringify({
          projectId: adjProjectId || null,
          qbAccountCode: adjQbCode,
          metricCategory: adjCategory,
          amountDeltaLocal: adjDelta,
          reason: adjReason,
        }),
      }),
    onSuccess: () => {
      setAdjReason('');
      setAdjDelta(0);
      setBanner({ type: 'success', text: 'Post-Close Adjustment submitted to High Board.' });
      void queryClient.invalidateQueries({ queryKey });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to create Post-Close Adjustment.',
      });
    },
  });

  const kpis = useMemo(() => {
    const variance = data?.varianceSummary ?? [];
    const sales = variance.find((v) => v.category === 'SALES')?.actualLocal ?? 0;
    const cogs = variance
      .filter((v) => v.category.startsWith('COGS_'))
      .reduce((sum, v) => sum + v.actualLocal, 0);
    const ga = variance.find((v) => v.category === 'GA')?.actualLocal ?? 0;
    return { sales, cogs, ga };
  }, [data]);

  if (isLoading) {
    return <div className="p-6 text-sm text-slate-600">Loading Monthly Close Workbench...</div>;
  }

  if (error || !data) {
    return (
      <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">
        {error instanceof ApiError ? error.message : 'Unable to load Monthly Close Workbench.'}
      </div>
    );
  }

  const isEditable = data.status === 'OPEN' || data.status === 'RETURNED';
  const isLocked = data.status === 'APPROVED_LOCKED';
  const canSubmit = isEditable && data.openErrorCount === 0 && !dirty;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <FileSpreadsheet className="h-6 w-6 text-indigo-600" />
            Monthly Close Workbench — {data.countryName} ({data.countryCode})
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Reconcile ERP &amp; QuickBooks actuals against forecast, clear exceptions, and submit
            monthly close. Status: <strong>{data.status}</strong>
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <label htmlFor="mc-year" className="text-xs font-medium text-slate-600">
            Year
          </label>
          <select
            id="mc-year"
            value={fiscalYear}
            onChange={(e) => {
              setDirty(false);
              setBanner(null);
              setFiscalYear(Number(e.target.value));
            }}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-sm"
          >
            <option value={2026}>2026</option>
            <option value={2027}>2027</option>
          </select>

          <label htmlFor="mc-month" className="text-xs font-medium text-slate-600">
            Month
          </label>
          <select
            id="mc-month"
            value={monthIndex}
            onChange={(e) => {
              setDirty(false);
              setBanner(null);
              setMonthIndex(Number(e.target.value));
            }}
            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-sm"
          >
            {MONTHS.map((m, idx) => (
              <option key={m} value={idx + 1}>
                {m} ({idx + 1})
              </option>
            ))}
          </select>

          <button
            type="button"
            disabled={!isEditable || reconcileMutation.isPending}
            onClick={() => reconcileMutation.mutate()}
            className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            <RefreshCw className="h-4 w-4" />
            Run Reconciliation
          </button>

          <button
            type="button"
            disabled={!canSubmit || submitMutation.isPending}
            onClick={() => submitMutation.mutate()}
            className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-1.5 text-sm font-medium text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            <Send className="h-4 w-4" />
            Submit Monthly Close
          </button>
        </div>
      </div>

      {data.openErrorCount > 0 && (
        <div className="flex items-center gap-2 rounded-lg border border-rose-300 bg-rose-50 px-4 py-3 text-sm text-rose-900">
          <AlertTriangle className="h-4 w-4 shrink-0" />
          <strong>BR-21 Reconciliation Gate:</strong> {data.openErrorCount} open ERROR
          reconciliation exception(s) block Monthly Close submission. Resolve all open errors in
          the Reconciliation Exceptions tab first.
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
          <p className="text-xs font-medium uppercase text-slate-500">
            Actual Sales ({data.currencyCode})
          </p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">
            {kpis.sales.toLocaleString('en-US', { maximumFractionDigits: 0 })}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">
            Actual COGS ({data.currencyCode})
          </p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">
            {kpis.cogs.toLocaleString('en-US', { maximumFractionDigits: 0 })}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">
            Actual G&amp;A ({data.currencyCode})
          </p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">
            {kpis.ga.toLocaleString('en-US', { maximumFractionDigits: 0 })}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Open Reconciliation Errors</p>
          <p
            className={`mt-1 text-2xl font-semibold ${
              data.openErrorCount > 0 ? 'text-rose-600' : 'text-emerald-600'
            }`}
          >
            {data.openErrorCount}
          </p>
        </div>
      </div>

      <div className="flex gap-2 border-b border-slate-200">
        {(
          [
            ['actuals', 'Actuals & Variance'],
            ['exceptions', `Reconciliation Exceptions (${data.exceptions.length})`],
            ['adjustments', `Post-Close Adjustments (${data.adjustments.length})`],
          ] as [WorkbenchTab, string][]
        ).map(([tab, label]) => (
          <button
            key={tab}
            type="button"
            onClick={() => setActiveTab(tab)}
            className={`border-b-2 px-4 py-2 text-sm font-medium ${
              activeTab === tab
                ? 'border-indigo-600 text-indigo-600'
                : 'border-transparent text-slate-600 hover:text-slate-900'
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {activeTab === 'actuals' && (
        <div className="space-y-6">
          <DataEntryToolbar
            datasetName="MONTHLY_ACTUALS"
            countryCode={countryCode}
            fiscalYear={fiscalYear}
            canEdit={isEditable}
            addLabel="+ Add Actual Line"
            onAddClick={() => {
              setDirty(true);
              setRows((prev) => [
                {
                  clientKey: `new-${Date.now()}`,
                  id: null,
                  projectId: null,
                  sourceSystem: 'ERP',
                  qbAccountCode: '20201',
                  metricCategory: 'GA',
                  amountLocal: 0,
                  externalReference: '',
                },
                ...prev,
              ]);
            }}
            onImported={() => {
              setDirty(false);
              void queryClient.invalidateQueries({ queryKey });
            }}
          />

          <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
            <div className="mb-3 flex items-center justify-between">
              <h2 className="text-base font-semibold text-slate-900">Actuals Entries</h2>
              <button
                type="button"
                disabled={!isEditable || !dirty || saveMutation.isPending}
                onClick={() => saveMutation.mutate()}
                className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white disabled:opacity-50"
              >
                <Save className="h-3.5 w-3.5" />
                Save Actuals
              </button>
            </div>

            <div className="overflow-x-auto">
              <table className="min-w-full divide-y divide-slate-200 text-xs">
                <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Source System</th>
                    <th className="px-3 py-2">Project</th>
                    <th className="px-3 py-2">Category</th>
                    <th className="px-3 py-2">QB Code</th>
                    <th className="px-3 py-2 text-right">Amount ({data.currencyCode})</th>
                    <th className="px-3 py-2">Reference</th>
                    <th className="px-2 py-2" aria-label="Actions" />
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {rows.map((row) => (
                    <tr key={row.clientKey}>
                      <td className="px-2 py-1.5">
                        <select
                          aria-label="Source System"
                          disabled={!isEditable}
                          value={row.sourceSystem}
                          onChange={(e) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey
                                  ? { ...r, sourceSystem: e.target.value as ActualsSourceSystem }
                                  : r,
                              ),
                            );
                          }}
                          className="rounded border border-slate-200 px-2 py-1"
                        >
                          <option value="ERP">ERP</option>
                          <option value="QUICKBOOKS">QUICKBOOKS</option>
                          <option value="CSV_FALLBACK">CSV_FALLBACK</option>
                        </select>
                      </td>
                      <td className="px-2 py-1.5">
                        <select
                          aria-label="Project"
                          disabled={!isEditable}
                          value={row.projectId ?? ''}
                          onChange={(e) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey
                                  ? { ...r, projectId: e.target.value || null }
                                  : r,
                              ),
                            );
                          }}
                          className="rounded border border-slate-200 px-2 py-1"
                        >
                          <option value="">Company / G&amp;A</option>
                          {data.projects.map((p) => (
                            <option key={p.id} value={p.id}>
                              {p.code}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="px-2 py-1.5">
                        <select
                          aria-label="Metric Category"
                          disabled={!isEditable}
                          value={row.metricCategory}
                          onChange={(e) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey
                                  ? {
                                      ...r,
                                      metricCategory: e.target.value as FinancialMetricCategory,
                                    }
                                  : r,
                              ),
                            );
                          }}
                          className="rounded border border-slate-200 px-2 py-1"
                        >
                          {CATEGORIES.map((c) => (
                            <option key={c} value={c}>
                              {c}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="px-2 py-1.5">
                        <input
                          aria-label="QB Account Code"
                          disabled={!isEditable}
                          value={row.qbAccountCode}
                          onChange={(e) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey
                                  ? { ...r, qbAccountCode: e.target.value }
                                  : r,
                              ),
                            );
                          }}
                          className="w-24 rounded border border-slate-200 px-2 py-1"
                        />
                      </td>
                      <td className="px-2 py-1.5">
                        <FormattedNumberInput
                          aria-label="Amount Local"
                          allowNegative
                          maxDecimals={2}
                          disabled={!isEditable}
                          value={row.amountLocal}
                          onChange={(val) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey ? { ...r, amountLocal: val } : r,
                              ),
                            );
                          }}
                          className="w-32 rounded border border-slate-200 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-2 py-1.5">
                        <input
                          aria-label="External Reference"
                          disabled={!isEditable}
                          value={row.externalReference}
                          onChange={(e) => {
                            setDirty(true);
                            setRows((prev) =>
                              prev.map((r) =>
                                r.clientKey === row.clientKey
                                  ? { ...r, externalReference: e.target.value }
                                  : r,
                              ),
                            );
                          }}
                          className="w-28 rounded border border-slate-200 px-2 py-1"
                        />
                      </td>
                      <td className="px-2 py-1.5 text-right">
                        {isEditable && (
                          <button
                            type="button"
                            aria-label="Remove actual line"
                            onClick={() => {
                              setDirty(true);
                              setRows((prev) => prev.filter((r) => r.clientKey !== row.clientKey));
                            }}
                            className="rounded p-1 text-slate-400 hover:bg-rose-50 hover:text-rose-600"
                          >
                            <Trash2 className="h-4 w-4" />
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                  {rows.length === 0 && (
                    <tr>
                      <td colSpan={7} className="px-3 py-6 text-center text-slate-500">
                        No actuals recorded for this month yet.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
            <h2 className="mb-3 text-base font-semibold text-slate-900">
              Forecast vs Actuals Variance ({MONTHS[monthIndex - 1]})
            </h2>
            <div className="overflow-x-auto">
              <table className="min-w-full divide-y divide-slate-200 text-xs">
                <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Category</th>
                    <th className="px-3 py-2 text-right">Forecast</th>
                    <th className="px-3 py-2 text-right">Actual</th>
                    <th className="px-3 py-2 text-right">Variance</th>
                    <th className="px-3 py-2 text-right">Var %</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.varianceSummary.map((v) => (
                    <tr key={v.category}>
                      <td className="px-3 py-2 font-medium text-slate-800">{v.category}</td>
                      <td className="px-3 py-2 text-right">
                        {v.forecastLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                      </td>
                      <td className="px-3 py-2 text-right">
                        {v.actualLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                      </td>
                      <td className="px-3 py-2 text-right font-medium">
                        {v.varianceLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                      </td>
                      <td className="px-3 py-2 text-right">
                        {v.variancePct !== null ? `${(v.variancePct * 100).toFixed(1)}%` : '—'}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {activeTab === 'exceptions' && (
        <div className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-base font-semibold text-slate-900">Reconciliation Exceptions</h2>
          {data.exceptions.map((ex) => (
            <div key={ex.id} className="rounded-lg border border-slate-200 p-4 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex items-center gap-2">
                  <span
                    className={`rounded-full px-2 py-0.5 text-xs font-semibold ${
                      ex.severity === 'ERROR'
                        ? 'bg-rose-100 text-rose-800'
                        : 'bg-amber-100 text-amber-800'
                    }`}
                  >
                    {ex.severity}
                  </span>
                  <span className="font-medium text-slate-900">{ex.sourceType}</span>
                </div>
                <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-700">
                  {ex.status}
                </span>
              </div>
              <p className="mt-2 text-slate-700">{ex.description}</p>
              {ex.status === 'OPEN' ? (
                <div className="mt-3 flex flex-wrap items-center gap-2">
                  <input
                    aria-label={`Resolution note for ${ex.id}`}
                    type="text"
                    value={resolutionNotes[ex.id] ?? ''}
                    onChange={(e) =>
                      setResolutionNotes((prev) => ({ ...prev, [ex.id]: e.target.value }))
                    }
                    placeholder="Enter resolution explanation..."
                    className="min-w-[260px] flex-1 rounded-lg border border-slate-300 px-3 py-1.5 text-xs"
                  />
                  <button
                    type="button"
                    disabled={!(resolutionNotes[ex.id] ?? '').trim() || resolveMutation.isPending}
                    onClick={() =>
                      resolveMutation.mutate({
                        exceptionId: ex.id,
                        status: 'RESOLVED',
                        resolutionNote: resolutionNotes[ex.id] ?? '',
                      })
                    }
                    className="inline-flex items-center gap-1 rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-medium text-white disabled:opacity-50"
                  >
                    <CheckCircle2 className="h-3.5 w-3.5" />
                    Mark Resolved
                  </button>
                </div>
              ) : (
                <p className="mt-2 text-xs text-slate-500">
                  Resolved by {ex.resolvedBy}: {ex.resolutionNote}
                </p>
              )}
            </div>
          ))}
          {data.exceptions.length === 0 && (
            <p className="text-sm text-slate-500">No reconciliation exceptions for this month.</p>
          )}
        </div>
      )}

      {activeTab === 'adjustments' && (
        <div className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-base font-semibold text-slate-900">Post-Close Adjustments</h2>

          {!isLocked && (
            <div className="flex items-center gap-2 rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
              <Lock className="h-4 w-4 shrink-0" />
              Post-Close Adjustments are only permitted on <strong>APPROVED_LOCKED</strong>{' '}
              months (BR-22).
            </div>
          )}

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-5">
            <div>
              <label htmlFor="adj-project" className="block text-xs font-medium text-slate-700">
                Project (Optional)
              </label>
              <select
                id="adj-project"
                disabled={!isLocked}
                value={adjProjectId}
                onChange={(e) => setAdjProjectId(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm"
              >
                <option value="">Company / G&amp;A</option>
                {data.projects.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="adj-category" className="block text-xs font-medium text-slate-700">
                Category
              </label>
              <select
                id="adj-category"
                disabled={!isLocked}
                value={adjCategory}
                onChange={(e) => setAdjCategory(e.target.value as FinancialMetricCategory)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm"
              >
                {CATEGORIES.map((c) => (
                  <option key={c} value={c}>
                    {c}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="adj-qb" className="block text-xs font-medium text-slate-700">
                QB Code
              </label>
              <input
                id="adj-qb"
                disabled={!isLocked}
                value={adjQbCode}
                onChange={(e) => setAdjQbCode(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm"
              />
            </div>
            <div>
              <label htmlFor="adj-delta" className="block text-xs font-medium text-slate-700">
                Delta Amount
              </label>
              <FormattedNumberInput
                id="adj-delta"
                allowNegative
                maxDecimals={2}
                disabled={!isLocked}
                value={adjDelta}
                onChange={(val) => setAdjDelta(val)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-right text-sm"
              />
            </div>
            <div>
              <label htmlFor="adj-reason" className="block text-xs font-medium text-slate-700">
                Reason
              </label>
              <input
                id="adj-reason"
                disabled={!isLocked}
                value={adjReason}
                onChange={(e) => setAdjReason(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm"
              />
            </div>
          </div>

          <button
            type="button"
            disabled={!isLocked || adjDelta === 0 || !adjReason.trim() || adjustmentMutation.isPending}
            onClick={() => adjustmentMutation.mutate()}
            className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white disabled:cursor-not-allowed disabled:opacity-50"
          >
            Submit Post-Close Adjustment
          </button>

          <div className="space-y-2 pt-2">
            {data.adjustments.map((a) => (
              <div key={a.id} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex items-center justify-between">
                  <span className="font-medium text-slate-900">
                    {a.metricCategory} ({a.qbAccountCode}) •{' '}
                    {a.amountDeltaLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                  </span>
                  <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-700">
                    {a.status}
                  </span>
                </div>
                <p className="mt-1 text-slate-700">{a.reason}</p>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
