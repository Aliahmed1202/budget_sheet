import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save, Settings, ShieldCheck } from 'lucide-react';
import { useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { ApiError, apiRequest } from '../../lib/apiClient';

interface TaxFxRateDto {
  fiscalYear: number;
  fxRateToUsd: number;
  vatRate: number;
  whtRate: number;
}

interface CountryRefDto {
  countryCode: string;
  name: string;
  currencyCode: string;
  currencyDecimals: number;
  isActive: boolean;
  taxFxRates: TaxFxRateDto[];
}

interface QbAccountDto {
  code: string;
  name: string;
  displayName: string;
  category: string;
  isActive: boolean;
}

interface RateCardItemDto {
  id: string;
  category: string;
  itemType: string;
  description: string;
  qbAccountCode: string;
  unit: string;
}

interface AuditEventDto {
  id: string;
  sequenceNumber: number;
  timestampUtc: string;
  actorName: string;
  actorRole: string | null;
  countryCode: string | null;
  entityType: string;
  action: string;
  details: string;
}

interface AuditIntegrityResult {
  isValid: boolean;
  totalEventsChecked: number;
  brokenSequenceNumber: number | null;
  message: string;
}

interface ProjectTaxOverrideDto {
  id: string;
  projectCode: string;
  projectName: string;
  countryCode: string;
  requestedVatRate: number | null;
  requestedWhtRate: number | null;
  reason: string;
  submittedBy: string;
}

interface ForecastAssignmentRowDto {
  forecastId: string;
  countryCode: string;
  countryName: string;
  fiscalYear: number;
  status: string;
  assignedPreparerRole: 'COUNTRY_MANAGER' | 'COUNTRY_FINANCE';
}

type AdminTab = 'taxfx' | 'audit' | 'catalogs';

export function SystemAdminPage() {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<AdminTab>('taxfx');
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [draftRates, setDraftRates] = useState<
    Record<string, { fxRateToUsd: number; vatRate: number; whtRate: number }>
  >({});
  const [integrity, setIntegrity] = useState<AuditIntegrityResult | null>(null);
  const [overrideComments, setOverrideComments] = useState<Record<string, string>>({});
  const [newQbCode, setNewQbCode] = useState('');
  const [newQbName, setNewQbName] = useState('');
  const [newQbCategory, setNewQbCategory] = useState<'RESOURCES' | 'SUBCO' | 'MATERIAL' | 'OTHERS' | 'MISC'>('OTHERS');
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const { data: taxOverrides = [] } = useQuery({
    queryKey: ['project-tax-overrides', 'PENDING'],
    enabled: tab === 'taxfx',
    queryFn: () =>
      apiRequest<ProjectTaxOverrideDto[]>('/api/v1/project-tax-overrides?status=PENDING'),
  });

  const { data: forecastAssignments = [] } = useQuery({
    queryKey: ['forecast-assignments', fiscalYear],
    enabled: tab === 'taxfx',
    queryFn: () =>
      apiRequest<ForecastAssignmentRowDto[]>(`/api/v1/forecasts/assignments?fiscalYear=${fiscalYear}`),
  });

  const assignPreparerMutation = useMutation({
    mutationFn: ({
      forecastId,
      targetRole,
    }: {
      forecastId: string;
      targetRole: 'COUNTRY_MANAGER' | 'COUNTRY_FINANCE';
    }) =>
      apiRequest(`/api/v1/forecasts/${forecastId}/delegate`, {
        method: 'POST',
        body: JSON.stringify({ targetRole }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: 'Forecast Builder assignment updated.' });
      void queryClient.invalidateQueries({ queryKey: ['forecast-assignments', fiscalYear] });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to update forecast assignment.',
      });
    },
  });

  const reviewOverrideMutation = useMutation({
    mutationFn: ({ id, approve, comments }: { id: string; approve: boolean; comments: string }) =>
      apiRequest(`/api/v1/project-tax-overrides/${id}/review`, {
        method: 'POST',
        body: JSON.stringify({ approve, comments: comments || null }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: 'Project VAT/WHT override decision saved.' });
      void queryClient.invalidateQueries({ queryKey: ['project-tax-overrides', 'PENDING'] });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to review project tax override.',
      });
    },
  });

  const { data: countries = [] } = useQuery({
    queryKey: ['ref-countries'],
    queryFn: () => apiRequest<CountryRefDto[]>('/api/v1/reference/countries'),
  });

  const { data: qbAccounts = [] } = useQuery({
    queryKey: ['ref-qb'],
    enabled: tab === 'catalogs',
    queryFn: () => apiRequest<QbAccountDto[]>('/api/v1/reference/qb-accounts'),
  });

  const upsertQbMutation = useMutation({
    mutationFn: () =>
      apiRequest('/api/v1/admin/reference/qb-accounts', {
        method: 'POST',
        body: JSON.stringify({
          code: newQbCode.trim(),
          name: newQbName.trim(),
          category: newQbCategory,
        }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: `Saved QuickBooks account ${newQbCode.trim()}.` });
      setNewQbCode('');
      setNewQbName('');
      void queryClient.invalidateQueries({ queryKey: ['ref-qb'] });
      void queryClient.invalidateQueries({ queryKey: ['ref-qb-accounts'] });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to save QuickBooks account.',
      });
    },
  });

  const { data: rateCard = [] } = useQuery({
    queryKey: ['ref-rate-card'],
    enabled: tab === 'catalogs',
    queryFn: () => apiRequest<RateCardItemDto[]>('/api/v1/reference/rate-card'),
  });

  const { data: auditEvents = [] } = useQuery({
    queryKey: ['admin-audit-events'],
    enabled: tab === 'audit',
    queryFn: () => apiRequest<AuditEventDto[]>('/api/v1/admin/audit/events?take=100'),
  });

  const saveRateMutation = useMutation({
    mutationFn: ({
      countryCode,
      fxRateToUsd,
      vatRate,
      whtRate,
    }: {
      countryCode: string;
      fxRateToUsd: number;
      vatRate: number;
      whtRate: number;
    }) =>
      apiRequest(`/api/v1/admin/reference/tax-fx/${countryCode}/${fiscalYear}`, {
        method: 'PUT',
        body: JSON.stringify({ fxRateToUsd, vatRate, whtRate }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: 'Tax & FX rate updated.' });
      void queryClient.invalidateQueries({ queryKey: ['ref-countries'] });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to update Tax & FX rate.',
      });
    },
  });

  const verifyMutation = useMutation({
    mutationFn: () => apiRequest<AuditIntegrityResult>('/api/v1/admin/audit/verify'),
    onSuccess: (res) => setIntegrity(res),
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to verify audit integrity.',
      });
    },
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <Settings className="h-6 w-6 text-indigo-600" />
            System Administration
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Manage country FX/Tax rates, inspect the tamper-evident audit chain, and view seeded
            QuickBooks &amp; Rate Card catalogs.
          </p>
        </div>
      </div>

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

      <div className="flex gap-2 border-b border-slate-200">
        {(
          [
            ['taxfx', 'Tax & FX Rates'],
            ['audit', 'Audit Log & Hash-Chain Integrity'],
            ['catalogs', 'QB Accounts & Rate Card'],
          ] as [AdminTab, string][]
        ).map(([t, label]) => (
          <button
            key={t}
            type="button"
            onClick={() => setTab(t)}
            className={`border-b-2 px-4 py-2 text-sm font-medium ${
              tab === t
                ? 'border-indigo-600 text-indigo-600'
                : 'border-transparent text-slate-600 hover:text-slate-900'
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {tab === 'taxfx' && (
        <div className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <h2 className="text-base font-semibold text-slate-900">
              Country FX &amp; Tax Configuration
            </h2>
            <div className="flex items-center gap-2">
              <label htmlFor="admin-fy" className="text-xs font-medium text-slate-600">
                Fiscal Year
              </label>
              <select
                id="admin-fy"
                value={fiscalYear}
                onChange={(e) => {
                  setDraftRates({});
                  setFiscalYear(Number(e.target.value));
                }}
                className="rounded-lg border border-slate-300 bg-white px-2.5 py-1 text-sm"
              >
                <option value={2026}>2026</option>
                <option value={2027}>2027</option>
              </select>
            </div>
          </div>

          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                <tr>
                  <th className="px-3 py-2">Country</th>
                  <th className="px-3 py-2">Currency</th>
                  <th className="px-3 py-2 text-right">FX / 1 USD</th>
                  <th className="px-3 py-2 text-right">VAT Rate (0..1)</th>
                  <th className="px-3 py-2 text-right">WHT Rate (0..1)</th>
                  <th className="px-3 py-2 text-right">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {countries.map((c) => {
                  const base = c.taxFxRates.find((r) => r.fiscalYear === fiscalYear) ?? {
                    fxRateToUsd: 1,
                    vatRate: 0.18,
                    whtRate: 0,
                  };
                  const current = draftRates[c.countryCode] ?? {
                    fxRateToUsd: base.fxRateToUsd,
                    vatRate: base.vatRate,
                    whtRate: base.whtRate,
                  };
                  return (
                    <tr key={c.countryCode}>
                      <td className="px-3 py-2 font-medium text-slate-900">
                        {c.name} ({c.countryCode})
                      </td>
                      <td className="px-3 py-2">{c.currencyCode}</td>
                      <td className="px-2 py-1.5 text-right">
                        <FormattedNumberInput
                          aria-label={`${c.countryCode} FX`}
                          maxDecimals={4}
                          value={current.fxRateToUsd}
                          onChange={(val) =>
                            setDraftRates((prev) => ({
                              ...prev,
                              [c.countryCode]: { ...current, fxRateToUsd: val },
                            }))
                          }
                          className="w-24 rounded border border-slate-200 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-2 py-1.5 text-right">
                        <FormattedNumberInput
                          aria-label={`${c.countryCode} VAT`}
                          maxDecimals={4}
                          value={current.vatRate}
                          onChange={(val) =>
                            setDraftRates((prev) => ({
                              ...prev,
                              [c.countryCode]: { ...current, vatRate: val },
                            }))
                          }
                          className="w-20 rounded border border-slate-200 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-2 py-1.5 text-right">
                        <FormattedNumberInput
                          aria-label={`${c.countryCode} WHT`}
                          maxDecimals={4}
                          value={current.whtRate}
                          onChange={(val) =>
                            setDraftRates((prev) => ({
                              ...prev,
                              [c.countryCode]: { ...current, whtRate: val },
                            }))
                          }
                          className="w-20 rounded border border-slate-200 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-3 py-1.5 text-right">
                        <button
                          type="button"
                          disabled={saveRateMutation.isPending}
                          onClick={() =>
                            saveRateMutation.mutate({
                              countryCode: c.countryCode,
                              ...current,
                            })
                          }
                          className="inline-flex items-center gap-1 rounded bg-indigo-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-indigo-700"
                        >
                          <Save className="h-3.5 w-3.5" />
                          Save
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'taxfx' && (
        <div className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <div>
            <h2 className="text-base font-semibold text-slate-900">
              Forecast Builder Access (Finance Assignment) — FY {fiscalYear}
            </h2>
            <p className="mt-0.5 text-xs text-slate-500">
              Forecast Builder is hidden from Country Finance until assigned below.
            </p>
          </div>
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                <tr>
                  <th className="px-3 py-2">Country</th>
                  <th className="px-3 py-2">Forecast Status</th>
                  <th className="px-3 py-2">Assigned Preparer</th>
                  <th className="px-3 py-2 text-right">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {forecastAssignments.map((a) => {
                  const isFinance = a.assignedPreparerRole === 'COUNTRY_FINANCE';
                  const editableStatus = a.status === 'DRAFT' || a.status === 'RETURNED';
                  return (
                    <tr key={a.forecastId}>
                      <td className="px-3 py-2 font-medium text-slate-900">
                        {a.countryName} ({a.countryCode})
                      </td>
                      <td className="px-3 py-2">
                        <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-medium text-slate-700">
                          {a.status}
                        </span>
                      </td>
                      <td className="px-3 py-2">
                        <span
                          className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${
                            isFinance
                              ? 'bg-emerald-50 text-emerald-700'
                              : 'bg-slate-100 text-slate-700'
                          }`}
                        >
                          {a.assignedPreparerRole}
                        </span>
                      </td>
                      <td className="px-3 py-2 text-right">
                        <button
                          type="button"
                          disabled={!editableStatus || assignPreparerMutation.isPending}
                          onClick={() =>
                            assignPreparerMutation.mutate({
                              forecastId: a.forecastId,
                              targetRole: isFinance ? 'COUNTRY_MANAGER' : 'COUNTRY_FINANCE',
                            })
                          }
                          className={`rounded px-2.5 py-1 text-xs font-medium disabled:opacity-40 ${
                            isFinance
                              ? 'border border-slate-300 bg-white text-slate-700 hover:bg-slate-50'
                              : 'bg-indigo-600 text-white hover:bg-indigo-700'
                          }`}
                        >
                          {isFinance ? 'Reassign to Manager' : 'Assign to Finance'}
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'taxfx' && (
        <div className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-base font-semibold text-slate-900">
            Pending Project VAT / WHT Override Requests ({taxOverrides.length})
          </h2>
          {taxOverrides.map((ov) => (
            <div key={ov.id} className="rounded-lg border border-slate-200 p-3 text-sm">
              <div className="flex flex-wrap justify-between gap-2 font-medium text-slate-900">
                <span>
                  {ov.projectCode} — {ov.projectName} ({ov.countryCode})
                </span>
                <span className="font-mono text-indigo-700">
                  {ov.requestedVatRate !== null ? `VAT ${(ov.requestedVatRate * 100).toFixed(2)}%` : ''}{' '}
                  {ov.requestedWhtRate !== null ? `WHT ${(ov.requestedWhtRate * 100).toFixed(2)}%` : ''}
                </span>
              </div>
              <p className="mt-1 text-slate-700">{ov.reason}</p>
              <p className="mt-1 text-xs text-slate-500">Submitted by {ov.submittedBy}</p>
              <div className="mt-2 flex flex-wrap items-center gap-2">
                <input
                  aria-label={`Override review comment ${ov.id}`}
                  type="text"
                  value={overrideComments[ov.id] ?? ''}
                  onChange={(e) =>
                    setOverrideComments((prev) => ({ ...prev, [ov.id]: e.target.value }))
                  }
                  placeholder="Review comments (required when returning)..."
                  className="min-w-[240px] flex-1 rounded border border-slate-300 px-2.5 py-1 text-xs"
                />
                <button
                  type="button"
                  disabled={reviewOverrideMutation.isPending}
                  onClick={() =>
                    reviewOverrideMutation.mutate({
                      id: ov.id,
                      approve: true,
                      comments: overrideComments[ov.id] ?? '',
                    })
                  }
                  className="rounded bg-emerald-600 px-3 py-1 text-xs font-medium text-white hover:bg-emerald-700"
                >
                  Approve
                </button>
                <button
                  type="button"
                  disabled={reviewOverrideMutation.isPending}
                  onClick={() =>
                    reviewOverrideMutation.mutate({
                      id: ov.id,
                      approve: false,
                      comments: overrideComments[ov.id] ?? '',
                    })
                  }
                  className="rounded bg-rose-600 px-3 py-1 text-xs font-medium text-white hover:bg-rose-700"
                >
                  Return
                </button>
              </div>
            </div>
          ))}
          {taxOverrides.length === 0 && (
            <p className="text-sm text-slate-500">No pending project VAT/WHT override requests.</p>
          )}
        </div>
      )}

      {tab === 'audit' && (
        <div className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-base font-semibold text-slate-900">
              Immutable Audit Trail (SHA-256 Hash Chain)
            </h2>
            <button
              type="button"
              disabled={verifyMutation.isPending}
              onClick={() => verifyMutation.mutate()}
              className="inline-flex items-center gap-1.5 rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-emerald-700"
            >
              <ShieldCheck className="h-4 w-4" />
              Verify Hash Chain
            </button>
          </div>

          {integrity && (
            <div
              className={`rounded-lg border px-4 py-3 text-sm ${
                integrity.isValid
                  ? 'border-emerald-200 bg-emerald-50 text-emerald-800'
                  : 'border-rose-200 bg-rose-50 text-rose-800'
              }`}
            >
              <strong>{integrity.isValid ? 'VALID' : 'TAMPER DETECTED'}</strong> — Checked{' '}
              {integrity.totalEventsChecked} events. {integrity.message}
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                <tr>
                  <th className="px-3 py-2">#</th>
                  <th className="px-3 py-2">Timestamp</th>
                  <th className="px-3 py-2">Actor</th>
                  <th className="px-3 py-2">Country</th>
                  <th className="px-3 py-2">Action</th>
                  <th className="px-3 py-2">Details</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {auditEvents.map((e) => (
                  <tr key={e.id}>
                    <td className="px-3 py-1.5 font-mono">{e.sequenceNumber}</td>
                    <td className="px-3 py-1.5 text-slate-500">
                      {new Date(e.timestampUtc).toLocaleString()}
                    </td>
                    <td className="px-3 py-1.5">{e.actorName}</td>
                    <td className="px-3 py-1.5">{e.countryCode ?? 'GLOBAL'}</td>
                    <td className="px-3 py-1.5 font-medium text-slate-900">{e.action}</td>
                    <td className="px-3 py-1.5 text-slate-600">{e.details}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'catalogs' && (
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
          <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="mb-3 text-base font-semibold text-slate-900">
              QuickBooks Accounts ({qbAccounts.length})
            </h2>
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (!newQbCode.trim() || !newQbName.trim()) return;
                upsertQbMutation.mutate();
              }}
              className="mb-3 flex flex-wrap items-center gap-2 rounded-lg border border-slate-200 bg-slate-50 p-2.5 text-xs"
            >
              <input
                type="text"
                placeholder="QB Code (e.g. 30193)"
                value={newQbCode}
                onChange={(e) => setNewQbCode(e.target.value)}
                className="w-28 rounded border border-slate-200 bg-white px-2 py-1 font-mono"
              />
              <input
                type="text"
                placeholder="Account Name"
                value={newQbName}
                onChange={(e) => setNewQbName(e.target.value)}
                className="min-w-[160px] flex-1 rounded border border-slate-200 bg-white px-2 py-1"
              />
              <select
                value={newQbCategory}
                onChange={(e) =>
                  setNewQbCategory(
                    e.target.value as 'RESOURCES' | 'SUBCO' | 'MATERIAL' | 'OTHERS' | 'MISC',
                  )
                }
                className="rounded border border-slate-200 bg-white px-2 py-1"
              >
                <option value="RESOURCES">RESOURCES</option>
                <option value="SUBCO">SUBCO</option>
                <option value="MATERIAL">MATERIAL</option>
                <option value="OTHERS">OTHERS</option>
                <option value="MISC">MISC</option>
              </select>
              <button
                type="submit"
                disabled={!newQbCode.trim() || !newQbName.trim() || upsertQbMutation.isPending}
                className="rounded bg-indigo-600 px-3 py-1 font-medium text-white hover:bg-indigo-700 disabled:opacity-50"
              >
                + Add QB Account
              </button>
            </form>
            <div className="max-h-96 overflow-y-auto">
              <table className="min-w-full divide-y divide-slate-200 text-xs">
                <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Code</th>
                    <th className="px-3 py-2">Display Name</th>
                    <th className="px-3 py-2">Category</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {qbAccounts.map((a) => (
                    <tr key={a.code}>
                      <td className="px-3 py-1.5 font-mono">{a.code}</td>
                      <td className="px-3 py-1.5">{a.displayName}</td>
                      <td className="px-3 py-1.5">{a.category}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="mb-3 text-base font-semibold text-slate-900">
              Others Rate Card ({rateCard.length})
            </h2>
            <div className="max-h-96 overflow-y-auto">
              <table className="min-w-full divide-y divide-slate-200 text-xs">
                <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Category</th>
                    <th className="px-3 py-2">Item Type</th>
                    <th className="px-3 py-2">QB Code</th>
                    <th className="px-3 py-2">Unit</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {rateCard.map((r) => (
                    <tr key={r.id}>
                      <td className="px-3 py-1.5">{r.category}</td>
                      <td className="px-3 py-1.5">{r.itemType}</td>
                      <td className="px-3 py-1.5 font-mono">{r.qbAccountCode}</td>
                      <td className="px-3 py-1.5">{r.unit}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
