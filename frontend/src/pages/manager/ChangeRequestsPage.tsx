import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { GitPullRequest, History, Lock, Send } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { useAuth } from '../../context/AuthContext';
import { ApiError, apiRequest } from '../../lib/apiClient';
import { MONTHS, type ForecastWorkspaceDto } from '../../types/forecast';

interface ProposedLineChangeDto {
  id: string;
  projectId: string | null;
  entityScope: string;
  metricKey: string;
  monthIndex: number;
  oldValue: number;
  newValue: number;
  deltaValue: number;
}

interface ChangeRequestDto {
  id: string;
  forecastId: string;
  countryCode: string;
  fiscalYear: number;
  baseVersion: number;
  status: 'PENDING' | 'APPROVED' | 'RETURNED';
  reason: string;
  submittedBy: string;
  submittedAtUtc: string;
  reviewedBy: string | null;
  reviewedAtUtc: string | null;
  reviewComments: string | null;
  proposedChanges: ProposedLineChangeDto[];
}

interface ForecastVersionDto {
  id: string;
  forecastId: string;
  version: number;
  status: string;
  createdBy: string;
  createdAtUtc: string;
  salesLocal: number;
  ebitdaLocal: number;
  netProfitLocal: number;
}

interface ProposedChangeInput {
  projectId: string | null;
  entityScope: 'GA_LINE' | 'SITE_TYPE';
  metricKey: string;
  monthIndex: number;
  oldValue: number;
  newValue: number;
}

export function ChangeRequestsPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const countryCode = user?.countryCode ?? 'BJ';
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [reason, setReason] = useState('');
  const [gaDraft, setGaDraft] = useState<Record<string, number[]>>({});
  const [siteDraft, setSiteDraft] = useState<Record<string, number[]>>({});
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const { data: forecast, isLoading: loadingForecast } = useQuery({
    queryKey: ['forecast-workspace', countryCode, fiscalYear],
    queryFn: () =>
      apiRequest<ForecastWorkspaceDto>(`/api/v1/forecasts/${countryCode}/${fiscalYear}`),
  });

  const { data: changeRequests = [] } = useQuery({
    queryKey: ['change-requests', countryCode, fiscalYear],
    queryFn: () =>
      apiRequest<ChangeRequestDto[]>(
        `/api/v1/change-requests?countryCode=${countryCode}&fiscalYear=${fiscalYear}`,
      ),
  });

  const { data: versions = [] } = useQuery({
    queryKey: ['forecast-versions', forecast?.id],
    enabled: Boolean(forecast?.id),
    queryFn: () =>
      apiRequest<ForecastVersionDto[]>(
        `/api/v1/change-requests/forecast/${forecast!.id}/versions`,
      ),
  });

  useEffect(() => {
    if (!forecast) return;
    const nextGa: Record<string, number[]> = {};
    for (const ga of forecast.gaLines) {
      nextGa[ga.id] = [...ga.monthlyAmountLocal];
    }
    const nextSite: Record<string, number[]> = {};
    for (const pl of forecast.projectLines) {
      for (const st of pl.siteTypes) {
        nextSite[st.id] = [...st.monthlyQty];
      }
    }
    setGaDraft(nextGa);
    setSiteDraft(nextSite);
  }, [forecast]);

  const projectCodeMap = useMemo(() => {
    const map = new Map<string, string>();
    if (!forecast) return map;
    for (const p of forecast.projects) {
      map.set(p.id, p.code);
    }
    return map;
  }, [forecast]);

  const proposedChanges = useMemo<ProposedChangeInput[]>(() => {
    if (!forecast) return [];
    const diffs: ProposedChangeInput[] = [];
    for (const ga of forecast.gaLines) {
      const draftMonths = gaDraft[ga.id];
      if (!draftMonths) continue;
      for (let i = 0; i < 12; i += 1) {
        const oldVal = ga.monthlyAmountLocal[i] ?? 0;
        const newVal = draftMonths[i] ?? 0;
        if (oldVal !== newVal) {
          diffs.push({
            projectId: null,
            entityScope: 'GA_LINE',
            metricKey: ga.id,
            monthIndex: i + 1,
            oldValue: oldVal,
            newValue: newVal,
          });
        }
      }
    }
    for (const pl of forecast.projectLines) {
      for (const st of pl.siteTypes) {
        const draftMonths = siteDraft[st.id];
        if (!draftMonths) continue;
        for (let i = 0; i < 12; i += 1) {
          const oldVal = st.monthlyQty[i] ?? 0;
          const newVal = draftMonths[i] ?? 0;
          if (oldVal !== newVal) {
            diffs.push({
              projectId: pl.projectId,
              entityScope: 'SITE_TYPE',
              metricKey: st.id,
              monthIndex: i + 1,
              oldValue: oldVal,
              newValue: newVal,
            });
          }
        }
      }
    }
    return diffs;
  }, [forecast, gaDraft, siteDraft]);

  const submitMutation = useMutation({
    mutationFn: () =>
      apiRequest<ChangeRequestDto>('/api/v1/change-requests', {
        method: 'POST',
        body: JSON.stringify({
          forecastId: forecast!.id,
          reason,
          proposedChanges,
        }),
      }),
    onSuccess: () => {
      setReason('');
      setBanner({
        type: 'success',
        text: 'Change Request submitted to High Board for review.',
      });
      void queryClient.invalidateQueries({ queryKey: ['change-requests', countryCode, fiscalYear] });
    },
    onError: (err) => {
      const msg = err instanceof ApiError ? err.message : 'Failed to submit Change Request.';
      setBanner({ type: 'error', text: msg });
    },
  });

  const isLockedForecast = forecast?.status === 'APPROVED_LOCKED';

  if (loadingForecast) {
    return <div className="p-6 text-sm text-slate-600">Loading Change Requests workspace...</div>;
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <GitPullRequest className="h-6 w-6 text-indigo-600" />
            Forecast Change Requests — {forecast?.countryName ?? countryCode} ({countryCode})
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Propose post-approval changes to an APPROVED_LOCKED forecast. Approved requests
            increment the version and archive an immutable snapshot.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <label htmlFor="cr-fiscal-year" className="text-sm font-medium text-slate-700">
            Fiscal Year
          </label>
          <select
            id="cr-fiscal-year"
            value={fiscalYear}
            onChange={(e) => {
              setBanner(null);
              setFiscalYear(Number(e.target.value));
            }}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-900"
          >
            <option value={2026}>2026</option>
            <option value={2027}>2027</option>
          </select>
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

      {!isLockedForecast && forecast && (
        <div className="flex items-center gap-2 rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-900">
          <Lock className="h-4 w-4 shrink-0" />
          Forecast v{forecast.version} is currently <strong>{forecast.status}</strong>. Change
          Requests are only enabled when the forecast is <strong>APPROVED_LOCKED</strong> (BR-05).
        </div>
      )}

      {forecast && (
        <div className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h2 className="text-base font-semibold text-slate-900">
              Propose Line-Item Changes (Baseline v{forecast.version})
            </h2>
            <span className="rounded-full bg-slate-100 px-3 py-1 text-xs font-medium text-slate-700">
              {proposedChanges.length} modified cell{proposedChanges.length === 1 ? '' : 's'}
            </span>
          </div>

          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                <tr>
                  <th className="px-3 py-2">G&amp;A Department / Category</th>
                  {MONTHS.map((m) => (
                    <th key={m} className="px-2 py-2 text-right">
                      {m}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {forecast.gaLines.map((ga) => (
                  <tr key={ga.id}>
                    <td className="px-3 py-1.5 font-medium text-slate-800">
                      {ga.department} — {ga.category}
                    </td>
                    {MONTHS.map((m, idx) => (
                      <td key={m} className="px-1 py-1">
                        <FormattedNumberInput
                          aria-label={`${ga.category} ${m}`}
                          maxDecimals={2}
                          disabled={!isLockedForecast}
                          value={gaDraft[ga.id]?.[idx] ?? 0}
                          onChange={(val) => {
                            setGaDraft((prev) => {
                              const next = [...(prev[ga.id] ?? ga.monthlyAmountLocal)];
                              next[idx] = val;
                              return { ...prev, [ga.id]: next };
                            });
                          }}
                          className="w-24 rounded border border-slate-200 px-1.5 py-1 text-right text-slate-900 disabled:bg-slate-50"
                        />
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {forecast.projectLines.some((pl) => pl.siteTypes.length > 0) && (
            <div className="overflow-x-auto pt-2">
              <table className="min-w-full divide-y divide-slate-200 text-xs">
                <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                  <tr>
                    <th className="px-3 py-2">Project / Site Type (Qty)</th>
                    {MONTHS.map((m) => (
                      <th key={m} className="px-2 py-2 text-right">
                        {m}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {forecast.projectLines.flatMap((pl) => {
                    const projectCode = projectCodeMap.get(pl.projectId) ?? pl.projectId;
                    return pl.siteTypes.map((st) => (
                      <tr key={st.id}>
                        <td className="px-3 py-1.5 font-medium text-slate-800">
                          {projectCode} / {st.typeCode}
                        </td>
                        {MONTHS.map((m, idx) => (
                          <td key={m} className="px-1 py-1">
                            <FormattedNumberInput
                              aria-label={`${projectCode} ${st.typeCode} ${m}`}
                              maxDecimals={6}
                              disabled={!isLockedForecast}
                              value={siteDraft[st.id]?.[idx] ?? 0}
                              onChange={(val) => {
                                setSiteDraft((prev) => {
                                  const next = [...(prev[st.id] ?? st.monthlyQty)];
                                  next[idx] = val;
                                  return { ...prev, [st.id]: next };
                                });
                              }}
                              className="w-24 rounded border border-slate-200 px-1.5 py-1 text-right text-slate-900 disabled:bg-slate-50"
                            />
                          </td>
                        ))}
                      </tr>
                    ));
                  })}
                </tbody>
              </table>
            </div>
          )}

          <div className="flex flex-wrap items-end gap-4 border-t border-slate-200 pt-4">
            <div className="min-w-[280px] flex-1">
              <label htmlFor="cr-reason" className="block text-xs font-medium text-slate-700">
                Business Justification (Required)
              </label>
              <input
                id="cr-reason"
                type="text"
                disabled={!isLockedForecast}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="Explain why these post-approval changes are needed..."
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900"
              />
            </div>

            <button
              type="button"
              disabled={
                !isLockedForecast ||
                proposedChanges.length === 0 ||
                !reason.trim() ||
                submitMutation.isPending
              }
              onClick={() => submitMutation.mutate()}
              className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <Send className="h-4 w-4" />
              {submitMutation.isPending ? 'Submitting...' : 'Submit Change Request'}
            </button>
          </div>
        </div>
      )}

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 text-base font-semibold text-slate-900">Change Request History</h2>
          <div className="space-y-3">
            {changeRequests.map((cr) => (
              <div key={cr.id} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex items-center justify-between">
                  <span className="font-medium text-slate-900">
                    v{cr.baseVersion} • {cr.proposedChanges.length} change(s)
                  </span>
                  <span
                    className={`rounded-full px-2.5 py-0.5 text-xs font-medium ${
                      cr.status === 'APPROVED'
                        ? 'bg-emerald-100 text-emerald-800'
                        : cr.status === 'RETURNED'
                          ? 'bg-rose-100 text-rose-800'
                          : 'bg-amber-100 text-amber-800'
                    }`}
                  >
                    {cr.status}
                  </span>
                </div>
                <p className="mt-1 text-slate-700">{cr.reason}</p>
                <p className="mt-1 text-xs text-slate-500">
                  Submitted by {cr.submittedBy} on{' '}
                  {new Date(cr.submittedAtUtc).toLocaleDateString()}
                </p>
                {cr.reviewComments && (
                  <p className="mt-1 rounded bg-slate-50 px-2 py-1 text-xs text-slate-700">
                    Board review: {cr.reviewComments}
                  </p>
                )}
              </div>
            ))}
            {changeRequests.length === 0 && (
              <p className="text-sm text-slate-500">No change requests submitted yet.</p>
            )}
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 flex items-center gap-2 text-base font-semibold text-slate-900">
            <History className="h-4 w-4 text-indigo-600" />
            Immutable Version Snapshots
          </h2>
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-xs">
              <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                <tr>
                  <th className="px-3 py-2">Version</th>
                  <th className="px-3 py-2 text-right">Sales</th>
                  <th className="px-3 py-2 text-right">EBITDA</th>
                  <th className="px-3 py-2 text-right">Net Profit</th>
                  <th className="px-3 py-2">Created By</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {versions.map((v) => (
                  <tr key={v.id}>
                    <td className="px-3 py-2 font-semibold text-slate-900">v{v.version}</td>
                    <td className="px-3 py-2 text-right">
                      {v.salesLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                    </td>
                    <td className="px-3 py-2 text-right">
                      {v.ebitdaLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                    </td>
                    <td className="px-3 py-2 text-right">
                      {v.netProfitLocal.toLocaleString('en-US', { maximumFractionDigits: 0 })}
                    </td>
                    <td className="px-3 py-2 text-slate-600">{v.createdBy}</td>
                  </tr>
                ))}
                {versions.length === 0 && (
                  <tr>
                    <td colSpan={5} className="px-3 py-6 text-center text-slate-500">
                      No version snapshots recorded yet.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  );
}
