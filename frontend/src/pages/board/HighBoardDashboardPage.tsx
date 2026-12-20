import { useQuery } from '@tanstack/react-query';
import { ArrowRight, Globe2, TrendingUp } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError, apiRequest } from '../../lib/apiClient';
import { MONTHS } from '../../types/forecast';

interface CountryPortfolioRowDto {
  countryCode: string;
  countryName: string;
  currencyCode: string;
  fxRateToUsd: number;
  forecastId: string | null;
  forecastStatus: string | null;
  forecastVersion: number;
  salesUsd: number;
  cogsUsd: number;
  grossProfitUsd: number;
  gaUsd: number;
  netProfitUsd: number;
  grossMarginPct: number | null;
  netMarginPct: number | null;
  pendingChangeRequests: number;
  pendingMonthlyCloses: number;
  openReconciliationErrors: number;
}

interface BoardPortfolioDto {
  fiscalYear: number;
  totalSalesUsd: number;
  totalCogsUsd: number;
  totalGrossProfitUsd: number;
  totalGaUsd: number;
  totalNetProfitUsd: number;
  consolidatedGrossMarginPct: number | null;
  consolidatedNetMarginPct: number | null;
  monthlySalesUsd: number[];
  monthlyCogsUsd: number[];
  monthlyGaUsd: number[];
  monthlyNetProfitUsd: number[];
  countries: CountryPortfolioRowDto[];
}

function fmtUsd(val: number): string {
  return `$${val.toLocaleString('en-US', { maximumFractionDigits: 0 })}`;
}

export function HighBoardDashboardPage() {
  const [fiscalYear, setFiscalYear] = useState(2026);

  const { data, isLoading, error } = useQuery({
    queryKey: ['board-portfolio', fiscalYear],
    queryFn: () =>
      apiRequest<BoardPortfolioDto>(`/api/v1/analytics/board/portfolio?fiscalYear=${fiscalYear}`),
  });

  if (isLoading) {
    return <div className="p-6 text-sm text-slate-600">Loading High Board Portfolio...</div>;
  }

  if (error || !data) {
    return (
      <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">
        {error instanceof ApiError ? error.message : 'Unable to load Board Portfolio.'}
      </div>
    );
  }

  const totalPending = data.countries.reduce(
    (s, c) =>
      s +
      c.pendingChangeRequests +
      c.pendingMonthlyCloses +
      (c.forecastStatus === 'SUBMITTED' ? 1 : 0),
    0,
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <Globe2 className="h-6 w-6 text-indigo-600" />
            High Board Consolidated Portfolio (USD)
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Group-wide forecast P&amp;L converted to USD across all active Hammer Group countries.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <label htmlFor="board-fy" className="text-sm font-medium text-slate-700">
            Fiscal Year
          </label>
          <select
            id="board-fy"
            value={fiscalYear}
            onChange={(e) => setFiscalYear(Number(e.target.value))}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium"
          >
            <option value={2026}>2026</option>
            <option value={2027}>2027</option>
          </select>

          <Link
            to="/board/approvals"
            className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700"
          >
            Approvals Queue ({totalPending})
            <ArrowRight className="h-4 w-4" />
          </Link>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Consolidated Sales</p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">{fmtUsd(data.totalSalesUsd)}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Total COGS</p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">{fmtUsd(data.totalCogsUsd)}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Gross Profit</p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">
            {fmtUsd(data.totalGrossProfitUsd)}
          </p>
          <p className="mt-0.5 text-xs text-slate-500">
            Margin:{' '}
            {data.consolidatedGrossMarginPct !== null
              ? `${(data.consolidatedGrossMarginPct * 100).toFixed(1)}%`
              : '—'}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Total G&amp;A</p>
          <p className="mt-1 text-2xl font-semibold text-slate-900">{fmtUsd(data.totalGaUsd)}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs font-medium uppercase text-slate-500">Net Profit</p>
          <p className="mt-1 text-2xl font-semibold text-emerald-700">
            {fmtUsd(data.totalNetProfitUsd)}
          </p>
          <p className="mt-0.5 text-xs text-slate-500">
            Margin:{' '}
            {data.consolidatedNetMarginPct !== null
              ? `${(data.consolidatedNetMarginPct * 100).toFixed(1)}%`
              : '—'}
          </p>
        </div>
      </div>

      <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <h2 className="mb-3 flex items-center gap-2 text-base font-semibold text-slate-900">
          <TrendingUp className="h-4 w-4 text-indigo-600" />
          Country Portfolio Breakdown (USD)
        </h2>
        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200 text-xs">
            <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
              <tr>
                <th className="px-3 py-2">Country</th>
                <th className="px-3 py-2">Status</th>
                <th className="px-3 py-2 text-right">FX / USD</th>
                <th className="px-3 py-2 text-right">Sales (USD)</th>
                <th className="px-3 py-2 text-right">COGS (USD)</th>
                <th className="px-3 py-2 text-right">G&amp;A (USD)</th>
                <th className="px-3 py-2 text-right">Net Profit (USD)</th>
                <th className="px-3 py-2 text-right">Net %</th>
                <th className="px-3 py-2 text-right">Pending CR / Close</th>
                <th className="px-3 py-2 text-right">Forecast</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {data.countries.map((c) => (
                <tr key={c.countryCode} className="hover:bg-slate-50">
                  <td className="px-3 py-2 font-medium text-slate-900">
                    {c.countryName} ({c.countryCode})
                  </td>
                  <td className="px-3 py-2">
                    <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-medium text-slate-700">
                      {c.forecastStatus ?? 'NO_FORECAST'}{' '}
                      {c.forecastVersion > 0 ? `v${c.forecastVersion}` : ''}
                    </span>
                  </td>
                  <td className="px-3 py-2 text-right text-slate-600">
                    {c.fxRateToUsd.toLocaleString('en-US')} {c.currencyCode}
                  </td>
                  <td className="px-3 py-2 text-right font-medium">{fmtUsd(c.salesUsd)}</td>
                  <td className="px-3 py-2 text-right">{fmtUsd(c.cogsUsd)}</td>
                  <td className="px-3 py-2 text-right">{fmtUsd(c.gaUsd)}</td>
                  <td className="px-3 py-2 text-right font-semibold text-slate-900">
                    {fmtUsd(c.netProfitUsd)}
                  </td>
                  <td className="px-3 py-2 text-right">
                    {c.netMarginPct !== null ? `${(c.netMarginPct * 100).toFixed(1)}%` : '—'}
                  </td>
                  <td className="px-3 py-2 text-right">
                    {c.pendingChangeRequests} CR / {c.pendingMonthlyCloses} MC
                  </td>
                  <td className="px-3 py-2 text-right">
                    <Link
                      to={`/manager/forecast?country=${c.countryCode}&year=${fiscalYear}`}
                      className="inline-flex items-center rounded-md border border-indigo-200 bg-indigo-50 px-2.5 py-1 text-[11px] font-medium text-indigo-700 hover:bg-indigo-100"
                    >
                      View Forecast
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <h2 className="mb-3 text-base font-semibold text-slate-900">
          Consolidated 12-Month USD Trajectory
        </h2>
        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200 text-xs">
            <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
              <tr>
                <th className="px-3 py-2">Metric (USD)</th>
                {MONTHS.map((m) => (
                  <th key={m} className="px-2 py-2 text-right">
                    {m}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              <tr>
                <td className="px-3 py-2 font-medium text-slate-900">Sales</td>
                {data.monthlySalesUsd.map((v, i) => (
                  <td key={MONTHS[i]} className="px-2 py-2 text-right">
                    {fmtUsd(v)}
                  </td>
                ))}
              </tr>
              <tr>
                <td className="px-3 py-2 font-medium text-slate-900">COGS</td>
                {data.monthlyCogsUsd.map((v, i) => (
                  <td key={MONTHS[i]} className="px-2 py-2 text-right">
                    {fmtUsd(v)}
                  </td>
                ))}
              </tr>
              <tr>
                <td className="px-3 py-2 font-medium text-slate-900">G&amp;A</td>
                {data.monthlyGaUsd.map((v, i) => (
                  <td key={MONTHS[i]} className="px-2 py-2 text-right">
                    {fmtUsd(v)}
                  </td>
                ))}
              </tr>
              <tr className="bg-slate-50 font-semibold">
                <td className="px-3 py-2 text-slate-900">Net Profit</td>
                {data.monthlyNetProfitUsd.map((v, i) => (
                  <td key={MONTHS[i]} className="px-2 py-2 text-right text-emerald-700">
                    {fmtUsd(v)}
                  </td>
                ))}
              </tr>
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
