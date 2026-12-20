import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRight, CheckCircle2, FileSpreadsheet, GitPullRequest } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { apiRequest } from '../../lib/apiClient';
import { formatMoney, type ForecastWorkspaceDto } from '../../types/forecast';

export function CountryManagerDashboardPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const [fiscalYear, setFiscalYear] = useState(2026);
  const countryCode = user?.countryCode ?? 'BJ';

  const workspaceQuery = useQuery({
    queryKey: ['forecast', countryCode, fiscalYear],
    queryFn: () => apiRequest<ForecastWorkspaceDto>(`/api/v1/forecasts/${countryCode}/${fiscalYear}`),
  });

  const handleRespondDelegation = async (approve: boolean) => {
    if (!workspaceQuery.data) return;
    await apiRequest(`/api/v1/forecasts/${workspaceQuery.data.id}/finance-request/respond`, {
      method: 'POST',
      body: JSON.stringify({ approve, note: approve ? 'Approved' : 'Declined' }),
    });
    await queryClient.invalidateQueries({ queryKey: ['forecast', countryCode, fiscalYear] });
  };

  const ws = workspaceQuery.data;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold text-slate-900">
            Country Overview — {ws?.countryName ?? countryCode}
          </h1>
          <p className="text-sm text-slate-600">
            Annual Forecast governance, project profitability, and Finance delegation status.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <select
            aria-label="Fiscal Year"
            value={fiscalYear}
            onChange={(e) => setFiscalYear(Number(e.target.value))}
            className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
          >
            <option value={2026}>FY 2026</option>
            <option value={2027}>FY 2027</option>
          </select>

          <Link
            to="/manager/forecast"
            className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700"
          >
            <FileSpreadsheet className="h-4 w-4" aria-hidden="true" />
            <span>Open Forecast Builder</span>
          </Link>
        </div>
      </div>

      {ws?.financeDelegationRequestStatus === 'PENDING' && (
        <div
          role="region"
          aria-label="Finance delegation request"
          className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-indigo-200 bg-indigo-50 p-4"
        >
          <div className="text-sm text-indigo-900">
            <p className="font-semibold">Country Finance requested to fill the Annual Plan</p>
            {ws.financeDelegationRequestNote && (
              <p className="mt-0.5 text-xs text-indigo-700">Note: {ws.financeDelegationRequestNote}</p>
            )}
          </div>
          <div className="flex gap-2">
            <button
              type="button"
              onClick={() => void handleRespondDelegation(false)}
              className="rounded-lg border border-indigo-300 bg-white px-3 py-1.5 text-xs font-medium text-indigo-700"
            >
              Decline
            </button>
            <button
              type="button"
              onClick={() => void handleRespondDelegation(true)}
              className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white"
            >
              Approve &amp; Assign to Finance
            </button>
          </div>
        </div>
      )}

      {ws?.status === 'PENDING_MANAGER_APPROVAL' && (
        <div className="flex items-center justify-between rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-5 w-5 text-amber-600" aria-hidden="true" />
            <span>
              Country Finance submitted the FY {ws.fiscalYear} Annual Plan for your review.
            </span>
          </div>
          <Link
            to="/manager/forecast"
            className="inline-flex items-center gap-1 font-semibold text-amber-900 underline"
          >
            <span>Review in Forecast Builder</span>
            <ArrowRight className="h-4 w-4" aria-hidden="true" />
          </Link>
        </div>
      )}

      {workspaceQuery.isLoading && (
        <div className="rounded-xl border border-slate-200 bg-white p-8 text-center text-sm text-slate-500">
          Loading {countryCode} {fiscalYear} forecast...
        </div>
      )}

      {ws && (
        <>
          <section aria-label="Country KPIs" className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">Annual Sales</p>
              <p className="mt-1 text-xl font-semibold text-slate-900">
                {formatMoney(ws.pnlSummary.totalSales, ws.currencyCode, ws.currencyDecimals)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">Total Direct COGS</p>
              <p className="mt-1 text-xl font-semibold text-slate-900">
                {formatMoney(ws.pnlSummary.totalCogs, ws.currencyCode, ws.currencyDecimals)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">Country G&amp;A (Counted Once)</p>
              <p className="mt-1 text-xl font-semibold text-slate-900">
                {formatMoney(ws.pnlSummary.totalGa, ws.currencyCode, ws.currencyDecimals)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">Net Profit (Pre-Fin &amp; Tax)</p>
              <p className="mt-1 text-xl font-semibold text-emerald-700">
                {formatMoney(ws.pnlSummary.totalNetProfit, ws.currencyCode, ws.currencyDecimals)}
              </p>
              <p className="mt-0.5 text-xs text-slate-500">
                Status: {ws.status} (v{ws.version})
              </p>
            </div>
          </section>

          <section className="rounded-xl border border-slate-200 bg-white shadow-sm">
            <div className="flex items-center justify-between border-b border-slate-200 px-5 py-4">
              <h2 className="text-base font-semibold text-slate-900">
                Project Portfolio ({ws.projects.length})
              </h2>
              <Link
                to="/manager/changes"
                className="inline-flex items-center gap-1 text-xs font-medium text-indigo-600 hover:underline"
              >
                <GitPullRequest className="h-3.5 w-3.5" aria-hidden="true" />
                <span>Change Requests</span>
              </Link>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs uppercase text-slate-500">
                  <tr>
                    <th className="px-4 py-3">Code</th>
                    <th className="px-4 py-3">Customer</th>
                    <th className="px-4 py-3">Project</th>
                    <th className="px-4 py-3">Sector</th>
                    <th className="px-4 py-3 text-right">Annual Sales</th>
                    <th className="px-4 py-3 text-right">Gross Profit</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {ws.projects.map((p) => {
                    const m = ws.projectMetricsByProjectId[p.id];
                    const sales = m ? m.salesLocal.reduce((a, b) => a + b, 0) : 0;
                    const gp = m ? m.grossProfitLocal.reduce((a, b) => a + b, 0) : 0;
                    return (
                      <tr key={p.id} className="hover:bg-slate-50">
                        <td className="px-4 py-2.5 font-mono text-xs font-medium">{p.code}</td>
                        <td className="px-4 py-2.5 text-xs">{p.customer}</td>
                        <td className="px-4 py-2.5 text-xs font-medium text-slate-900">{p.name}</td>
                        <td className="px-4 py-2.5 text-xs text-slate-600">{p.sector}</td>
                        <td className="px-4 py-2.5 text-right text-xs">
                          {formatMoney(sales, ws.currencyCode, ws.currencyDecimals)}
                        </td>
                        <td className="px-4 py-2.5 text-right text-xs font-medium text-emerald-700">
                          {formatMoney(gp, ws.currencyCode, ws.currencyDecimals)}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </section>
        </>
      )}
    </div>
  );
}
