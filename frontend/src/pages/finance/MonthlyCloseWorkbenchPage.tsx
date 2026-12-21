import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  Download,
  FileSpreadsheet,
  Lock,
  RefreshCw,
  Save,
  Send,
  Trash2,
  Upload,
} from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { DataEntryToolbar } from '../../components/ingestion/DataEntryToolbar';
import { useAuth } from '../../context/AuthContext';
import { ApiError, apiRequest, getAccessToken } from '../../lib/apiClient';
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

interface QbAccountRefDto {
  code: string;
  name: string;
  displayName: string;
  category: string;
  colorGroup: string;
  sortOrder: number;
  isActive: boolean;
}

function mapQbCategoryToMetric(qbCategory: string, isCompanyGa: boolean): FinancialMetricCategory {
  if (isCompanyGa) return 'GA';
  switch (qbCategory.toUpperCase()) {
    case 'RESOURCES':
      return 'COGS_RESOURCES';
    case 'SUBCO':
      return 'COGS_SUBCO';
    case 'MATERIAL':
      return 'COGS_MATERIALS';
    case 'MISC':
      return 'COGS_MISC';
    default:
      return 'COGS_OTHER';
  }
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

const PROJECT_GRID_COLUMNS: {
  category: FinancialMetricCategory;
  label: string;
  defaultQb: string;
}[] = [
  { category: 'SALES', label: 'Sales', defaultQb: '4000' },
  { category: 'COGS_RESOURCES', label: 'Resources', defaultQb: '2030' },
  { category: 'COGS_SUBCO', label: 'Subco', defaultQb: '2034' },
  { category: 'COGS_MATERIALS', label: 'Materials', defaultQb: '2024' },
  { category: 'COGS_OTHER', label: 'Others COGS', defaultQb: '2041' },
  { category: 'COGS_MISC', label: 'Direct Misc', defaultQb: '2041' },
];

const COUNTRY_GRID_ROWS: {
  category: FinancialMetricCategory;
  label: string;
  defaultQb: string;
}[] = [
  { category: 'GA', label: 'Country G&A Expenses', defaultQb: '30291' },
  { category: 'OTHER_OPEX', label: 'Other Expenses (Dep / FX / Interest)', defaultQb: '2040' },
];

function formatNullableMoney(val: number | null): string {
  if (val === null || !Number.isFinite(val)) return '';
  return val.toLocaleString('en-US', { maximumFractionDigits: 2 });
}

function ExcelCellInput({
  value,
  onChange,
  disabled,
  ariaLabel,
}: {
  value: number | null;
  onChange: (val: number | null) => void;
  disabled?: boolean;
  ariaLabel: string;
}) {
  const [focused, setFocused] = useState(false);
  const [draftText, setDraftText] = useState(() => formatNullableMoney(value));

  useEffect(() => {
    if (!focused) {
      setDraftText(formatNullableMoney(value));
    }
  }, [value, focused]);

  return (
    <input
      type="text"
      inputMode="decimal"
      aria-label={ariaLabel}
      disabled={disabled}
      placeholder="—"
      value={focused ? draftText : formatNullableMoney(value)}
      onFocus={() => {
        setFocused(true);
        setDraftText(value === null ? '' : String(value));
      }}
      onChange={(e) => {
        const raw = e.target.value;
        setDraftText(raw);
        const cleaned = raw.replace(/,/g, '').trim();
        if (cleaned === '') {
          onChange(null);
          return;
        }
        const parsed = Number(cleaned);
        if (Number.isFinite(parsed)) {
          onChange(parsed);
        }
      }}
      onBlur={() => {
        setFocused(false);
        const cleaned = draftText.replace(/,/g, '').trim();
        if (cleaned === '') {
          onChange(null);
          setDraftText('');
          return;
        }
        const parsed = Number(cleaned);
        if (Number.isFinite(parsed)) {
          onChange(parsed);
          setDraftText(formatNullableMoney(parsed));
        } else {
          setDraftText(formatNullableMoney(value));
        }
      }}
      className="w-28 rounded border border-slate-200 bg-white px-2 py-1 text-right font-mono text-xs text-slate-900 placeholder:text-slate-300 focus:border-indigo-500 focus:outline-none disabled:bg-slate-50 disabled:text-slate-500"
    />
  );
}

type WorkbenchTab = 'actuals' | 'exceptions' | 'adjustments';

export function MonthlyCloseWorkbenchPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const countryCode = user?.countryCode ?? 'BJ';
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [monthIndex, setMonthIndex] = useState(1);
  const [activeTab, setActiveTab] = useState<WorkbenchTab>('actuals');
  const [actualsViewMode, setActualsViewMode] = useState<'qb51' | 'grid' | 'lines'>('qb51');
  const [qbFilter, setQbFilter] = useState('');
  const [gridSourceSystem, setGridSourceSystem] = useState<ActualsSourceSystem>('ERP');
  const [rows, setRows] = useState<EditableActualRow[]>([]);
  const [dirty, setDirty] = useState(false);
  const [resolutionNotes, setResolutionNotes] = useState<Record<string, string>>({});
  const [adjProjectId, setAdjProjectId] = useState<string>('');
  const [adjQbCode, setAdjQbCode] = useState('20201');
  const [adjCategory, setAdjCategory] = useState<FinancialMetricCategory>('GA');
  const [adjDelta, setAdjDelta] = useState<number>(0);
  const [adjReason, setAdjReason] = useState('');
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);
  const [exportingTemplate, setExportingTemplate] = useState(false);
  const qbFileInputRef = useRef<HTMLInputElement | null>(null);

  const handleExportTemplate = async () => {
    if (!data) return;
    setExportingTemplate(true);
    try {
      const token = getAccessToken();
      const res = await fetch(`/api/v1/monthly-close/${data.id}/export-template`, {
        headers: token ? { Authorization: `Bearer ${token}` } : {},
        credentials: 'include',
      });
      if (!res.ok) {
        throw new Error(`Export failed (${res.status})`);
      }
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `Hammer_${data.countryCode}_Actuals_Template_${data.fiscalYear}_${String(data.monthIndex).padStart(2, '0')}.xlsx`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      setBanner({
        type: 'success',
        text: `Downloaded ${data.countryCode} country Excel template (${data.projects.length} projects). Fill and upload via Import QB P&L (.xlsx).`,
      });
    } catch (err) {
      setBanner({
        type: 'error',
        text: err instanceof Error ? err.message : 'Failed to export Excel template.',
      });
    } finally {
      setExportingTemplate(false);
    }
  };

  const qbQuery = useQuery({
    queryKey: ['ref-qb-accounts'],
    queryFn: () => apiRequest<QbAccountRefDto[]>('/api/v1/reference/qb-accounts'),
  });
  const qbAccounts = useMemo(
    () => (Array.isArray(qbQuery.data) ? qbQuery.data.filter((a) => a.isActive) : []),
    [qbQuery.data],
  );
  const allQbAccounts = useMemo(() => {
    const known = new Set(qbAccounts.map((a) => a.code.trim()));
    const extras: QbAccountRefDto[] = [];
    for (const r of rows) {
      const code = r.qbAccountCode.trim();
      if (!code || r.metricCategory === 'SALES' || known.has(code)) continue;
      known.add(code);
      extras.push({
        code,
        name: `QB ${code}`,
        displayName: `${code} (Imported)`,
        category: r.metricCategory,
        colorGroup: 'Slate',
        sortOrder: 9000 + extras.length,
        isActive: true,
      });
    }
    return [...qbAccounts, ...extras];
  }, [qbAccounts, rows]);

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

  const importQbPnlMutation = useMutation({
    mutationFn: async (file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      const token = getAccessToken();
      const res = await fetch(`/api/v1/monthly-close/${data!.id}/import-qb-pnl`, {
        method: 'POST',
        headers: token ? { Authorization: `Bearer ${token}` } : {},
        credentials: 'include',
        body: formData,
      });
      if (!res.ok) {
        const txt = await res.text();
        throw new Error(txt || `Import failed (${res.status})`);
      }
      return (await res.json()) as MonthlyCloseWorkspaceDto;
    },
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKey, updated);
      setDirty(false);
      setBanner({
        type: 'success',
        text: `Imported ${updated.actuals.length} QuickBooks P&L lines for ${MONTHS[monthIndex - 1]} ${fiscalYear}.`,
      });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof Error ? err.message : 'Failed to import QuickBooks P&L file.',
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
              setActualsViewMode('lines');
              setDirty(true);
              setRows((prev) => [
                {
                  clientKey: `new-${Date.now()}`,
                  id: null,
                  projectId: null,
                  sourceSystem: gridSourceSystem,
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
            <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
              <div className="flex flex-wrap items-center gap-3">
                <h2 className="text-base font-semibold text-slate-900">Actuals Entries</h2>
                <div
                  role="group"
                  aria-label="Actuals view mode"
                  className="inline-flex rounded-lg border border-slate-200 bg-slate-50 p-0.5 text-xs"
                >
                  <button
                    type="button"
                    onClick={() => setActualsViewMode('qb51')}
                    className={`rounded-md px-2.5 py-1 font-medium transition ${
                      actualsViewMode === 'qb51'
                        ? 'bg-white text-slate-900 shadow-sm'
                        : 'text-slate-600 hover:text-slate-900'
                    }`}
                  >
                    QB Accounts ({allQbAccounts.length})
                  </button>
                  <button
                    type="button"
                    onClick={() => setActualsViewMode('grid')}
                    className={`rounded-md px-2.5 py-1 font-medium transition ${
                      actualsViewMode === 'grid'
                        ? 'bg-white text-slate-900 shadow-sm'
                        : 'text-slate-600 hover:text-slate-900'
                    }`}
                  >
                    Summary Grid
                  </button>
                  <button
                    type="button"
                    onClick={() => setActualsViewMode('lines')}
                    className={`rounded-md px-2.5 py-1 font-medium transition ${
                      actualsViewMode === 'lines'
                        ? 'bg-white text-slate-900 shadow-sm'
                        : 'text-slate-600 hover:text-slate-900'
                    }`}
                  >
                    Detailed Lines ({rows.length})
                  </button>
                </div>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                {actualsViewMode !== 'lines' && (
                  <label className="flex items-center gap-1.5 text-xs text-slate-600">
                    <span>Source:</span>
                    <select
                      aria-label="Grid Source System"
                      disabled={!isEditable}
                      value={gridSourceSystem}
                      onChange={(e) =>
                        setGridSourceSystem(e.target.value as ActualsSourceSystem)
                      }
                      className="rounded border border-slate-200 px-2 py-1 text-xs text-slate-800"
                    >
                      <option value="ERP">ERP</option>
                      <option value="QUICKBOOKS">QUICKBOOKS</option>
                      <option value="CSV_FALLBACK">CSV_FALLBACK</option>
                    </select>
                  </label>
                )}
                <input
                  ref={qbFileInputRef}
                  type="file"
                  accept=".xlsx"
                  className="hidden"
                  onChange={(e) => {
                    const file = e.target.files?.[0];
                    e.target.value = '';
                    if (file) {
                      importQbPnlMutation.mutate(file);
                    }
                  }}
                />
                <button
                  type="button"
                  disabled={exportingTemplate}
                  onClick={() => void handleExportTemplate()}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-sky-300 bg-sky-50 px-3 py-1.5 text-xs font-medium text-sky-800 hover:bg-sky-100 disabled:opacity-50"
                >
                  <Download className="h-3.5 w-3.5" />
                  {exportingTemplate ? 'Exporting...' : 'Export Country Template (.xlsx)'}
                </button>
                <button
                  type="button"
                  disabled={!isEditable || importQbPnlMutation.isPending}
                  onClick={() => qbFileInputRef.current?.click()}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-emerald-300 bg-emerald-50 px-3 py-1.5 text-xs font-medium text-emerald-800 hover:bg-emerald-100 disabled:opacity-50"
                >
                  <Upload className="h-3.5 w-3.5" />
                  {importQbPnlMutation.isPending ? 'Importing...' : 'Import QB P&L (.xlsx)'}
                </button>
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
            </div>

            <div className="mb-3 rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-[11px] text-slate-600">
              <span className="font-semibold text-slate-800">3 Ways to Enter Actuals:</span>{' '}
              <span className="font-medium text-emerald-800">1. QuickBooks Sync / Import QB P&amp;L</span> (mapped by Cost Center ID) •{' '}
              <span className="font-medium text-sky-800">2. Export Country Excel Template</span> (fill &amp; re-import) •{' '}
              <span className="font-medium text-indigo-800">3. Manual Entry</span> in the grid below.
            </div>

            {actualsViewMode === 'qb51' ? (
              (() => {
                const getQbCellAmount = (
                  projectId: string | null,
                  qbCode: string,
                  categoryOverride?: FinancialMetricCategory,
                ): number | null => {
                  const matching = rows.filter(
                    (r) =>
                      (r.projectId ?? null) === projectId &&
                      (categoryOverride === 'SALES'
                        ? r.metricCategory === 'SALES'
                        : r.qbAccountCode.trim() === qbCode && r.metricCategory !== 'SALES'),
                  );
                  if (matching.length === 0) return null;
                  return matching.reduce((acc, r) => acc + r.amountLocal, 0);
                };

                const setQbCellAmount = (
                  projectId: string | null,
                  qbCode: string,
                  category: FinancialMetricCategory,
                  val: number | null,
                ) => {
                  setDirty(true);
                  setRows((prev) => {
                    const isMatch = (r: EditableActualRow) =>
                      (r.projectId ?? null) === projectId &&
                      (category === 'SALES'
                        ? r.metricCategory === 'SALES'
                        : r.qbAccountCode.trim() === qbCode && r.metricCategory !== 'SALES');
                    const idx = prev.findIndex(isMatch);
                    if (val === null) {
                      return prev.filter((r) => !isMatch(r));
                    }
                    if (idx >= 0) {
                      const target = prev[idx];
                      const nextRows = prev.filter((r, i) => i === idx || !isMatch(r));
                      return nextRows.map((r) =>
                        r.clientKey === target.clientKey
                          ? { ...r, amountLocal: val, qbAccountCode: qbCode, metricCategory: category }
                          : r,
                      );
                    }
                    return [
                      ...prev,
                      {
                        clientKey: `qb51-${projectId ?? 'ga'}-${qbCode}-${category}-${Date.now()}`,
                        id: null,
                        projectId,
                        sourceSystem: gridSourceSystem,
                        qbAccountCode: qbCode,
                        metricCategory: category,
                        amountLocal: val,
                        externalReference: '',
                      },
                    ];
                  });
                };

                const q = qbFilter.trim().toLowerCase();
                const visibleAccounts = q
                  ? allQbAccounts.filter(
                      (a) =>
                        a.code.toLowerCase().includes(q) ||
                        a.name.toLowerCase().includes(q) ||
                        a.category.toLowerCase().includes(q),
                    )
                  : allQbAccounts;

                const salesRowTotal = data.projects.reduce(
                  (acc, p) => acc + (getQbCellAmount(p.id, '4000', 'SALES') ?? 0),
                  0,
                );
                const gaExpenseTotal = allQbAccounts.reduce(
                  (acc, a) => acc + (getQbCellAmount(null, a.code) ?? 0),
                  0,
                );
                const projectExpenseTotals = data.projects.map((p) =>
                  allQbAccounts.reduce((acc, a) => acc + (getQbCellAmount(p.id, a.code) ?? 0), 0),
                );
                const grandExpenseTotal =
                  gaExpenseTotal + projectExpenseTotals.reduce((a, b) => a + b, 0);

                return (
                  <div className="space-y-3">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <input
                        type="search"
                        aria-label="Filter 51 QB Accounts"
                        value={qbFilter}
                        onChange={(e) => setQbFilter(e.target.value)}
                        placeholder="Search QB code or account name..."
                        className="w-64 rounded-lg border border-slate-200 px-3 py-1.5 text-xs focus:border-indigo-500 focus:outline-none"
                      />
                      <span className="text-xs text-slate-500">
                        Showing {visibleAccounts.length} of {allQbAccounts.length} QB accounts across{' '}
                        {data.projects.length} projects + Company / G&amp;A
                      </span>
                    </div>

                    <div className="max-h-[62vh] overflow-auto rounded-lg border border-slate-200">
                      <table className="w-full border-separate border-spacing-0 text-left text-xs">
                        <thead className="sticky top-0 z-30 bg-slate-50 text-[11px] font-semibold uppercase text-slate-600">
                          <tr>
                            <th className="sticky left-0 z-40 w-[75px] min-w-[75px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                              QB Code
                            </th>
                            <th className="sticky left-[75px] z-40 w-[220px] min-w-[220px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                              Account Name
                            </th>
                            <th className="sticky left-[295px] z-40 w-[95px] min-w-[95px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                              Bucket
                            </th>
                            <th className="border-b border-slate-200 bg-amber-50/60 px-2 py-2 text-right text-amber-900">
                              Company / G&amp;A
                            </th>
                            {data.projects.map((p) => (
                              <th
                                key={p.id}
                                title={p.name}
                                className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right"
                              >
                                {p.code}
                              </th>
                            ))}
                            <th className="border-b border-l border-slate-200 bg-slate-100 px-2.5 py-2 text-right">
                              Row Total
                            </th>
                          </tr>
                        </thead>
                        <tbody>
                          <tr className="bg-emerald-50/40">
                            <td className="sticky left-0 z-20 w-[75px] min-w-[75px] border-b border-slate-200 bg-emerald-50 px-2 py-1.5 font-mono font-semibold text-emerald-900">
                              4000
                            </td>
                            <td className="sticky left-[75px] z-20 w-[220px] min-w-[220px] border-b border-slate-200 bg-emerald-50 px-2 py-1.5 font-semibold text-emerald-950">
                              Sales (Revenue)
                            </td>
                            <td className="sticky left-[295px] z-20 w-[95px] min-w-[95px] border-b border-r-2 border-slate-200 bg-emerald-50 px-2 py-1.5 text-[10px] font-semibold text-emerald-800">
                              SALES
                            </td>
                            <td className="border-b border-slate-200 px-2 py-1.5 text-right text-slate-400">
                              —
                            </td>
                            {data.projects.map((p) => (
                              <td key={p.id} className="border-b border-slate-200 px-1.5 py-1 text-right">
                                <ExcelCellInput
                                  ariaLabel={`${p.code} Sales`}
                                  disabled={!isEditable}
                                  value={getQbCellAmount(p.id, '4000', 'SALES')}
                                  onChange={(val) => setQbCellAmount(p.id, '4000', 'SALES', val)}
                                />
                              </td>
                            ))}
                            <td className="border-b border-l border-slate-200 bg-emerald-50 px-2.5 py-1.5 text-right font-mono font-semibold text-emerald-900">
                              {Math.round(salesRowTotal).toLocaleString('en-US')}
                            </td>
                          </tr>

                          {visibleAccounts.map((acct) => {
                            const gaVal = getQbCellAmount(null, acct.code) ?? 0;
                            const projSum = data.projects.reduce(
                              (acc, p) => acc + (getQbCellAmount(p.id, acct.code) ?? 0),
                              0,
                            );
                            const rowSum = gaVal + projSum;
                            return (
                              <tr key={acct.code} className="hover:bg-slate-50/60">
                                <td className="sticky left-0 z-20 w-[75px] min-w-[75px] border-b border-slate-100 bg-white px-2 py-1.5 font-mono font-medium text-slate-700">
                                  {acct.code}
                                </td>
                                <td className="sticky left-[75px] z-20 w-[220px] min-w-[220px] border-b border-slate-100 bg-white px-2 py-1.5 text-slate-900">
                                  {acct.name}
                                </td>
                                <td className="sticky left-[295px] z-20 w-[95px] min-w-[95px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 text-[10px] font-medium text-slate-500">
                                  {acct.category}
                                </td>
                                <td className="border-b border-slate-100 bg-amber-50/20 px-1.5 py-1 text-right">
                                  <ExcelCellInput
                                    ariaLabel={`Company GA ${acct.code}`}
                                    disabled={!isEditable}
                                    value={getQbCellAmount(null, acct.code)}
                                    onChange={(val) =>
                                      setQbCellAmount(
                                        null,
                                        acct.code,
                                        mapQbCategoryToMetric(acct.category, true),
                                        val,
                                      )
                                    }
                                  />
                                </td>
                                {data.projects.map((p) => (
                                  <td key={p.id} className="border-b border-slate-100 px-1.5 py-1 text-right">
                                    <ExcelCellInput
                                      ariaLabel={`${p.code} ${acct.code}`}
                                      disabled={!isEditable}
                                      value={getQbCellAmount(p.id, acct.code)}
                                      onChange={(val) =>
                                        setQbCellAmount(
                                          p.id,
                                          acct.code,
                                          mapQbCategoryToMetric(acct.category, false),
                                          val,
                                        )
                                      }
                                    />
                                  </td>
                                ))}
                                <td className="border-b border-l border-slate-100 bg-slate-50 px-2.5 py-1.5 text-right font-mono font-medium text-slate-800">
                                  {rowSum !== 0 ? Math.round(rowSum).toLocaleString('en-US') : '—'}
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                        <tfoot className="sticky bottom-0 z-30 bg-slate-100 font-mono text-xs font-semibold text-slate-900">
                          <tr>
                            <td
                              colSpan={3}
                              className="sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 bg-slate-100 px-2.5 py-2 font-sans"
                            >
                              TOTAL EXPENSES (51 QB) ({data.currencyCode})
                            </td>
                            <td className="border-t-2 border-slate-200 bg-amber-50 px-2.5 py-2 text-right">
                              {Math.round(gaExpenseTotal).toLocaleString('en-US')}
                            </td>
                            {projectExpenseTotals.map((t, i) => (
                              <td
                                key={data.projects[i].id}
                                className="border-t-2 border-slate-200 bg-slate-100 px-2.5 py-2 text-right"
                              >
                                {Math.round(t).toLocaleString('en-US')}
                              </td>
                            ))}
                            <td className="border-t-2 border-l border-slate-200 bg-slate-200/70 px-2.5 py-2 text-right">
                              {Math.round(grandExpenseTotal).toLocaleString('en-US')}
                            </td>
                          </tr>
                        </tfoot>
                      </table>
                    </div>
                  </div>
                );
              })()
            ) : actualsViewMode === 'grid' ? (
              (() => {
                const getCellAmount = (
                  projectId: string | null,
                  category: FinancialMetricCategory,
                ): number | null => {
                  const matching = rows.filter(
                    (r) => (r.projectId ?? null) === projectId && r.metricCategory === category,
                  );
                  if (matching.length === 0) return null;
                  return matching.reduce((acc, r) => acc + r.amountLocal, 0);
                };

                const setCellAmount = (
                  projectId: string | null,
                  category: FinancialMetricCategory,
                  defaultQb: string,
                  val: number | null,
                ) => {
                  setDirty(true);
                  setRows((prev) => {
                    const idx = prev.findIndex(
                      (r) =>
                        (r.projectId ?? null) === projectId && r.metricCategory === category,
                    );
                    if (val === null) {
                      return prev.filter(
                        (r) =>
                          !((r.projectId ?? null) === projectId && r.metricCategory === category),
                      );
                    }
                    if (idx >= 0) {
                      const target = prev[idx];
                      const nextRows = prev.filter(
                        (r, i) =>
                          i === idx ||
                          !((r.projectId ?? null) === projectId && r.metricCategory === category),
                      );
                      return nextRows.map((r) =>
                        r.clientKey === target.clientKey ? { ...r, amountLocal: val } : r,
                      );
                    }
                    return [
                      ...prev,
                      {
                        clientKey: `grid-${projectId ?? 'country'}-${category}-${Date.now()}`,
                        id: null,
                        projectId,
                        sourceSystem: gridSourceSystem,
                        qbAccountCode: defaultQb,
                        metricCategory: category,
                        amountLocal: val,
                        externalReference: '',
                      },
                    ];
                  });
                };

                const colTotals = PROJECT_GRID_COLUMNS.map((col) =>
                  data.projects.reduce(
                    (acc, p) => acc + (getCellAmount(p.id, col.category) ?? 0),
                    0,
                  ),
                );
                const totalProjSales = colTotals[0] ?? 0;
                const totalProjCogs =
                  (colTotals[1] ?? 0) +
                  (colTotals[2] ?? 0) +
                  (colTotals[3] ?? 0) +
                  (colTotals[4] ?? 0);
                const totalProjMisc = colTotals[5] ?? 0;
                const totalProjGp = totalProjSales - totalProjCogs;
                const countryGa = getCellAmount(null, 'GA');
                const countryOther = getCellAmount(null, 'OTHER_OPEX');
                const countryNetProfit =
                  totalProjGp - totalProjMisc - (countryGa ?? 0) - (countryOther ?? 0);

                return (
                  <div className="space-y-5">
                    <div className="overflow-x-auto rounded-lg border border-slate-200">
                      <table className="min-w-full border-separate border-spacing-0 text-left text-xs">
                        <thead className="bg-slate-50 text-[11px] font-semibold uppercase text-slate-600">
                          <tr>
                            <th className="sticky left-0 z-20 min-w-[95px] border-b border-slate-200 bg-slate-50 px-2.5 py-2">
                              Project ID
                            </th>
                            <th className="sticky left-[95px] z-20 min-w-[175px] border-b border-r-2 border-slate-200 bg-slate-50 px-2.5 py-2">
                              Project Name
                            </th>
                            {PROJECT_GRID_COLUMNS.map((col) => (
                              <th
                                key={col.category}
                                className="border-b border-slate-200 px-2 py-2 text-right"
                              >
                                {col.label}
                              </th>
                            ))}
                            <th className="border-b border-slate-200 bg-slate-100/70 px-2.5 py-2 text-right">
                              Total COGS
                            </th>
                            <th className="border-b border-slate-200 bg-emerald-50/70 px-2.5 py-2 text-right text-emerald-900">
                              Gross Profit
                            </th>
                          </tr>
                        </thead>
                        <tbody>
                          {data.projects.length === 0 ? (
                            <tr>
                              <td
                                colSpan={PROJECT_GRID_COLUMNS.length + 4}
                                className="px-3 py-6 text-center text-slate-500"
                              >
                                No projects found for {countryCode}.
                              </td>
                            </tr>
                          ) : (
                            data.projects.map((proj) => {
                              const s = getCellAmount(proj.id, 'SALES') ?? 0;
                              const res = getCellAmount(proj.id, 'COGS_RESOURCES') ?? 0;
                              const sub = getCellAmount(proj.id, 'COGS_SUBCO') ?? 0;
                              const mat = getCellAmount(proj.id, 'COGS_MATERIALS') ?? 0;
                              const oth = getCellAmount(proj.id, 'COGS_OTHER') ?? 0;
                              const cogs = res + sub + mat + oth;
                              const gp = s - cogs;
                              const hasAny =
                                s !== 0 ||
                                cogs !== 0 ||
                                (getCellAmount(proj.id, 'COGS_MISC') ?? 0) !== 0;

                              return (
                                <tr key={proj.id} className="hover:bg-slate-50/60">
                                  <td className="sticky left-0 z-10 border-b border-slate-100 bg-white px-2.5 py-1.5 font-mono font-medium text-slate-800">
                                    {proj.code}
                                  </td>
                                  <td className="sticky left-[95px] z-10 border-b border-r-2 border-slate-200 bg-white px-2.5 py-1.5 text-slate-700">
                                    {proj.name}
                                  </td>
                                  {PROJECT_GRID_COLUMNS.map((col) => (
                                    <td
                                      key={col.category}
                                      className="border-b border-slate-100 px-1.5 py-1 text-right"
                                    >
                                      <ExcelCellInput
                                        ariaLabel={`${proj.code} ${col.label}`}
                                        disabled={!isEditable}
                                        value={getCellAmount(proj.id, col.category)}
                                        onChange={(val) =>
                                          setCellAmount(proj.id, col.category, col.defaultQb, val)
                                        }
                                      />
                                    </td>
                                  ))}
                                  <td className="border-b border-slate-100 bg-slate-50/60 px-2.5 py-1.5 text-right font-mono font-medium text-slate-800">
                                    {hasAny ? Math.round(cogs).toLocaleString('en-US') : '—'}
                                  </td>
                                  <td
                                    className={`border-b border-slate-100 bg-emerald-50/30 px-2.5 py-1.5 text-right font-mono font-semibold ${
                                      gp < 0 ? 'text-rose-700' : 'text-emerald-800'
                                    }`}
                                  >
                                    {hasAny ? Math.round(gp).toLocaleString('en-US') : '—'}
                                  </td>
                                </tr>
                              );
                            })
                          )}
                        </tbody>
                        <tfoot className="bg-slate-100 font-mono text-xs font-semibold text-slate-900">
                          <tr>
                            <td
                              colSpan={2}
                              className="sticky left-0 z-20 border-t-2 border-r-2 border-slate-200 bg-slate-100 px-2.5 py-2 font-sans"
                            >
                              TOTAL PROJECTS ({data.currencyCode})
                            </td>
                            {colTotals.map((t, i) => (
                              <td
                                key={PROJECT_GRID_COLUMNS[i].category}
                                className="border-t-2 border-slate-200 px-2.5 py-2 text-right"
                              >
                                {Math.round(t).toLocaleString('en-US')}
                              </td>
                            ))}
                            <td className="border-t-2 border-slate-200 px-2.5 py-2 text-right">
                              {Math.round(totalProjCogs).toLocaleString('en-US')}
                            </td>
                            <td
                              className={`border-t-2 border-slate-200 bg-emerald-50 px-2.5 py-2 text-right ${
                                totalProjGp < 0 ? 'text-rose-700' : 'text-emerald-900'
                              }`}
                            >
                              {Math.round(totalProjGp).toLocaleString('en-US')}
                            </td>
                          </tr>
                        </tfoot>
                      </table>
                    </div>

                    <div className="grid gap-4 md:grid-cols-2">
                      <div className="rounded-lg border border-slate-200 p-3">
                        <h3 className="mb-2 text-xs font-semibold uppercase tracking-wide text-slate-600">
                          Company / Country-Level Actuals ({data.currencyCode})
                        </h3>
                        <div className="space-y-2">
                          {COUNTRY_GRID_ROWS.map((cr) => (
                            <div
                              key={cr.category}
                              className="flex items-center justify-between gap-3 text-xs"
                            >
                              <span className="font-medium text-slate-700">{cr.label}</span>
                              <ExcelCellInput
                                ariaLabel={cr.label}
                                disabled={!isEditable}
                                value={getCellAmount(null, cr.category)}
                                onChange={(val) =>
                                  setCellAmount(null, cr.category, cr.defaultQb, val)
                                }
                              />
                            </div>
                          ))}
                        </div>
                      </div>

                      <div className="flex flex-col justify-between rounded-lg border border-indigo-200 bg-indigo-50/50 p-3 text-xs">
                        <div className="font-semibold uppercase tracking-wide text-indigo-900">
                          Actual Month Summary ({MONTHS[monthIndex - 1]} {fiscalYear})
                        </div>
                        <div className="mt-2 space-y-1 font-mono">
                          <div className="flex justify-between">
                            <span className="font-sans text-slate-600">Project Gross Profit</span>
                            <span className="font-semibold text-slate-900">
                              {Math.round(totalProjGp).toLocaleString('en-US')} {data.currencyCode}
                            </span>
                          </div>
                          <div className="flex justify-between">
                            <span className="font-sans text-slate-600">Direct Misc + Country G&amp;A + Other</span>
                            <span className="text-rose-700">
                              {Math.round(
                                totalProjMisc + (countryGa ?? 0) + (countryOther ?? 0),
                              ).toLocaleString('en-US')}{' '}
                              {data.currencyCode}
                            </span>
                          </div>
                          <div className="flex justify-between border-t border-indigo-200 pt-1 text-sm font-bold">
                            <span className="font-sans text-indigo-950">Actual Net Profit</span>
                            <span
                              className={
                                countryNetProfit < 0 ? 'text-rose-700' : 'text-indigo-900'
                              }
                            >
                              {Math.round(countryNetProfit).toLocaleString('en-US')}{' '}
                              {data.currencyCode}
                            </span>
                          </div>
                        </div>
                      </div>
                    </div>
                  </div>
                );
              })()
            ) : (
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
            )}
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
