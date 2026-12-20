import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, ClipboardCheck, XCircle } from 'lucide-react';
import { useState } from 'react';
import { ApiError, apiRequest } from '../../lib/apiClient';

interface PendingForecastApprovalDto {
  forecastId: string;
  countryCode: string;
  countryName: string;
  currencyCode: string;
  fiscalYear: number;
  version: number;
  submittedBy: string | null;
  submittedAtUtc: string | null;
  salesUsd: number;
  netProfitUsd: number;
}

interface PendingChangeRequestApprovalDto {
  changeRequestId: string;
  forecastId: string;
  countryCode: string;
  fiscalYear: number;
  baseVersion: number;
  reason: string;
  submittedBy: string;
  submittedAtUtc: string;
  changeCount: number;
}

interface PendingMonthlyCloseApprovalDto {
  monthlyCloseId: string;
  countryCode: string;
  countryName: string;
  fiscalYear: number;
  monthIndex: number;
  submittedBy: string | null;
  submittedAtUtc: string | null;
  openErrorCount: number;
}

interface PendingAdjustmentApprovalDto {
  adjustmentId: string;
  monthlyCloseId: string;
  countryCode: string;
  fiscalYear: number;
  monthIndex: number;
  metricCategory: string;
  qbAccountCode: string;
  amountDeltaLocal: number;
  reason: string;
  submittedBy: string;
  submittedAtUtc: string;
}

interface ProjectTaxOverrideDto {
  id: string;
  projectId: string;
  projectCode: string;
  projectName: string;
  countryCode: string;
  requestedVatRate: number | null;
  requestedWhtRate: number | null;
  reason: string;
  status: string;
  submittedBy: string;
  submittedAtUtc: string;
}

interface BoardApprovalsQueueDto {
  fiscalYear: number;
  forecasts: PendingForecastApprovalDto[];
  changeRequests: PendingChangeRequestApprovalDto[];
  monthlyCloses: PendingMonthlyCloseApprovalDto[];
  adjustments: PendingAdjustmentApprovalDto[];
}

export function BoardApprovalsPage() {
  const queryClient = useQueryClient();
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [comments, setComments] = useState<Record<string, string>>({});
  const [banner, setBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const queryKey = ['board-approvals', fiscalYear];
  const { data, isLoading, error } = useQuery({
    queryKey,
    queryFn: () =>
      apiRequest<BoardApprovalsQueueDto>(
        `/api/v1/analytics/board/approvals?fiscalYear=${fiscalYear}`,
      ),
  });

  const { data: taxOverrides = [] } = useQuery({
    queryKey: ['project-tax-overrides', 'PENDING'],
    queryFn: () =>
      apiRequest<ProjectTaxOverrideDto[]>('/api/v1/project-tax-overrides?status=PENDING'),
  });

  const reviewMutation = useMutation({
    mutationFn: ({ url, approve, comment }: { url: string; approve: boolean; comment: string }) =>
      apiRequest(url, {
        method: 'POST',
        body: JSON.stringify({ approve, comments: comment || null }),
      }),
    onSuccess: () => {
      setBanner({ type: 'success', text: 'Decision recorded.' });
      void queryClient.invalidateQueries({ queryKey });
      void queryClient.invalidateQueries({ queryKey: ['board-portfolio', fiscalYear] });
      void queryClient.invalidateQueries({ queryKey: ['project-tax-overrides', 'PENDING'] });
    },
    onError: (err) => {
      setBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to submit review decision.',
      });
    },
  });

  if (isLoading) {
    return <div className="p-6 text-sm text-slate-600">Loading High Board Approvals Queue...</div>;
  }

  if (error || !data) {
    return (
      <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">
        {error instanceof ApiError ? error.message : 'Unable to load Approvals Queue.'}
      </div>
    );
  }

  function renderActions(itemId: string, url: string) {
    const comment = comments[itemId] ?? '';
    return (
      <div className="mt-3 flex flex-wrap items-center gap-2">
        <input
          aria-label={`Review comment for ${itemId}`}
          type="text"
          value={comment}
          onChange={(e) => setComments((prev) => ({ ...prev, [itemId]: e.target.value }))}
          placeholder="Review comments (required when returning/rejecting)..."
          className="min-w-[240px] flex-1 rounded-lg border border-slate-300 px-3 py-1.5 text-xs"
        />
        <button
          type="button"
          disabled={reviewMutation.isPending}
          onClick={() => reviewMutation.mutate({ url, approve: true, comment })}
          className="inline-flex items-center gap-1 rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-emerald-700 disabled:opacity-50"
        >
          <CheckCircle2 className="h-3.5 w-3.5" />
          Approve
        </button>
        <button
          type="button"
          disabled={reviewMutation.isPending}
          onClick={() => reviewMutation.mutate({ url, approve: false, comment })}
          className="inline-flex items-center gap-1 rounded-lg bg-rose-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-rose-700 disabled:opacity-50"
        >
          <XCircle className="h-3.5 w-3.5" />
          Return / Reject
        </button>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <ClipboardCheck className="h-6 w-6 text-indigo-600" />
            High Board Approvals Queue
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Review submitted Annual Forecasts, Change Requests, Monthly Closes, and Post-Close
            Adjustments.
          </p>
        </div>

        <div className="flex items-center gap-2">
          <label htmlFor="approvals-fy" className="text-sm font-medium text-slate-700">
            Fiscal Year
          </label>
          <select
            id="approvals-fy"
            value={fiscalYear}
            onChange={(e) => setFiscalYear(Number(e.target.value))}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium"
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

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Submitted Annual Forecasts ({data.forecasts.length})
          </h2>
          <div className="space-y-3">
            {data.forecasts.map((f) => (
              <div key={f.forecastId} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex justify-between font-medium text-slate-900">
                  <span>
                    {f.countryName} ({f.countryCode}) — {f.fiscalYear} v{f.version}
                  </span>
                  <span>Sales: ${f.salesUsd.toLocaleString('en-US', { maximumFractionDigits: 0 })}</span>
                </div>
                <p className="mt-1 text-xs text-slate-500">Submitted by {f.submittedBy}</p>
                {renderActions(f.forecastId, `/api/v1/forecasts/${f.forecastId}/board-review`)}
              </div>
            ))}
            {data.forecasts.length === 0 && (
              <p className="text-sm text-slate-500">No forecasts awaiting review.</p>
            )}
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Forecast Change Requests ({data.changeRequests.length})
          </h2>
          <div className="space-y-3">
            {data.changeRequests.map((cr) => (
              <div key={cr.changeRequestId} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex justify-between font-medium text-slate-900">
                  <span>
                    {cr.countryCode} {cr.fiscalYear} (v{cr.baseVersion})
                  </span>
                  <span>{cr.changeCount} line change(s)</span>
                </div>
                <p className="mt-1 text-slate-700">{cr.reason}</p>
                <p className="mt-1 text-xs text-slate-500">Submitted by {cr.submittedBy}</p>
                {renderActions(
                  cr.changeRequestId,
                  `/api/v1/change-requests/${cr.changeRequestId}/review`,
                )}
              </div>
            ))}
            {data.changeRequests.length === 0 && (
              <p className="text-sm text-slate-500">No pending change requests.</p>
            )}
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Submitted Monthly Closes ({data.monthlyCloses.length})
          </h2>
          <div className="space-y-3">
            {data.monthlyCloses.map((mc) => (
              <div key={mc.monthlyCloseId} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex justify-between font-medium text-slate-900">
                  <span>
                    {mc.countryName} ({mc.countryCode}) — {mc.fiscalYear}-{String(mc.monthIndex).padStart(2, '0')}
                  </span>
                  <span>Open Errors: {mc.openErrorCount}</span>
                </div>
                <p className="mt-1 text-xs text-slate-500">Submitted by {mc.submittedBy}</p>
                {renderActions(
                  mc.monthlyCloseId,
                  `/api/v1/monthly-close/${mc.monthlyCloseId}/review`,
                )}
              </div>
            ))}
            {data.monthlyCloses.length === 0 && (
              <p className="text-sm text-slate-500">No monthly closes awaiting review.</p>
            )}
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Post-Close Adjustments ({data.adjustments.length})
          </h2>
          <div className="space-y-3">
            {data.adjustments.map((adj) => (
              <div key={adj.adjustmentId} className="rounded-lg border border-slate-200 p-3 text-sm">
                <div className="flex justify-between font-medium text-slate-900">
                  <span>
                    {adj.countryCode} {adj.fiscalYear}-{String(adj.monthIndex).padStart(2, '0')} •{' '}
                    {adj.metricCategory}
                  </span>
                  <span>{adj.amountDeltaLocal.toLocaleString('en-US')}</span>
                </div>
                <p className="mt-1 text-slate-700">{adj.reason}</p>
                <p className="mt-1 text-xs text-slate-500">Submitted by {adj.submittedBy}</p>
                {renderActions(
                  adj.adjustmentId,
                  `/api/v1/monthly-close/adjustments/${adj.adjustmentId}/review`,
                )}
              </div>
            ))}
            {data.adjustments.length === 0 && (
              <p className="text-sm text-slate-500">No post-close adjustments awaiting review.</p>
            )}
          </div>
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm lg:col-span-2">
          <h2 className="mb-3 text-base font-semibold text-slate-900">
            Project VAT / WHT Override Requests ({taxOverrides.length})
          </h2>
          <div className="space-y-3">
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
                {renderActions(ov.id, `/api/v1/project-tax-overrides/${ov.id}/review`)}
              </div>
            ))}
            {taxOverrides.length === 0 && (
              <p className="text-sm text-slate-500">
                No project VAT / WHT override requests awaiting review.
              </p>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
