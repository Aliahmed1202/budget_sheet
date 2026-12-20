import { useQuery } from '@tanstack/react-query';
import { BarChart3, Download, Search, TrendingDown, TrendingUp } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useAuth } from '../../context/AuthContext';
import { ApiError, apiRequest } from '../../lib/apiClient';
import { compareProjectCodeAsc } from '../../types/forecast';

interface CountryOption {
  countryCode: string;
  name: string;
}

interface AnalysisMonthlySeriesDto {
  monthIndex: number;
  label: string;
  forecastSales: number;
  actualSales: number;
  forecastCogs: number;
  actualCogs: number;
  forecastGa: number;
  actualGa: number;
  forecastNetProfit: number;
  actualNetProfit: number;
}

interface AnalysisProjectRowDto {
  countryCode: string;
  projectCode: string;
  projectName: string;
  customer: string;
  sector: string;
  sales: number;
  cogsAndMisc: number;
  grossProfit: number;
  grossMarginPct: number | null;
  shareOfSalesPct: number;
}

interface AnalysisGroupRowDto {
  name: string;
  projectCount: number;
  sales: number;
  cogsAndMisc: number;
  grossProfit: number;
  grossMarginPct: number | null;
  shareOfSalesPct: number;
}

interface AnalysisCostBucketsDto {
  resources: number;
  subco: number;
  materials: number;
  others: number;
  misc: number;
  ga: number;
}

interface AnalysisWorkspaceDto {
  countryCode: string;
  countryName: string;
  currencyCode: string;
  fiscalYear: number;
  inUsd: boolean;
  totalForecastSales: number;
  totalActualSales: number;
  totalForecastCogs: number;
  totalActualCogs: number;
  totalForecastGa: number;
  totalActualGa: number;
  totalForecastNetProfit: number;
  totalActualNetProfit: number;
  monthlySeries: AnalysisMonthlySeriesDto[];
  totalForecastGrossProfit?: number;
  totalActualGrossProfit?: number;
  totalForecastMisc?: number;
  otherRevenueSales?: number;
  otherRevenueCogs?: number;
  otherRevenueGrossProfit?: number;
  coreNetProfitExOtherRevenue?: number;
  costBuckets?: AnalysisCostBucketsDto | null;
  projectBreakdown?: AnalysisProjectRowDto[] | null;
  sectorBreakdown?: AnalysisGroupRowDto[] | null;
  customerBreakdown?: AnalysisGroupRowDto[] | null;
}

type ChartMetric = 'SALES' | 'COGS' | 'GP' | 'NET';
type AnalysisTab = 'MONTHLY' | 'PROJECTS' | 'GROUPS';

function pctStr(num: number, den: number): string {
  return den !== 0 ? `${((num / den) * 100).toFixed(1)}%` : '—';
}

function downloadCsv(filename: string, rows: (string | number)[][]) {
  const csv = rows
    .map((r) =>
      r
        .map((cell) => {
          const s = String(cell ?? '');
          return /[",\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
        })
        .join(','),
    )
    .join('\n');
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

export function FinancialAnalysisPage() {
  const { user } = useAuth();
  const isGlobal = user?.role === 'HIGH_BOARD' || user?.role === 'SYSTEM_ADMIN';
  const [countryCode, setCountryCode] = useState(isGlobal ? 'ALL' : (user?.countryCode ?? 'BJ'));
  const [fiscalYear, setFiscalYear] = useState(2026);
  const [inUsd, setInUsd] = useState(isGlobal);
  const [chartMetric, setChartMetric] = useState<ChartMetric>('SALES');
  const [activeTab, setActiveTab] = useState<AnalysisTab>('MONTHLY');
  const [searchTerm, setSearchTerm] = useState('');
  const [customerFilter, setCustomerFilter] = useState('ALL');
  const [sectorFilter, setSectorFilter] = useState('ALL');

  const { data: countries = [] } = useQuery({
    queryKey: ['ref-countries'],
    queryFn: () => apiRequest<CountryOption[]>('/api/v1/reference/countries'),
  });

  const { data, isLoading, error } = useQuery({
    queryKey: ['financial-analysis', countryCode, fiscalYear, inUsd],
    queryFn: () =>
      apiRequest<AnalysisWorkspaceDto>(
        `/api/v1/analytics/financial?countryCode=${countryCode}&fiscalYear=${fiscalYear}&inUsd=${inUsd}`,
      ),
  });

  const fmt = (v: number) =>
    data?.inUsd
      ? `$${Math.round(v).toLocaleString('en-US')}`
      : Math.round(v).toLocaleString('en-US');

  const fmtSigned = (v: number) => {
    const abs = fmt(Math.abs(v));
    if (v > 0) return `+${abs}`;
    if (v < 0) return `-${abs}`;
    return abs;
  };

  const derived = useMemo(() => {
    if (!data) return null;

    const totalFcMisc = data.totalForecastMisc ?? 0;
    const totalFcDirectCogsMisc = data.totalForecastCogs + totalFcMisc;
    const totalFcGp =
      data.totalForecastGrossProfit !== undefined && data.totalForecastGrossProfit !== 0
        ? data.totalForecastGrossProfit
        : data.totalForecastSales - totalFcDirectCogsMisc;
    const totalActGp =
      data.totalActualGrossProfit !== undefined && data.totalActualGrossProfit !== 0
        ? data.totalActualGrossProfit
        : data.totalActualSales - data.totalActualCogs;

    const otherRevSales = data.otherRevenueSales ?? 0;
    const otherRevCogs = data.otherRevenueCogs ?? 0;
    const otherRevGp = data.otherRevenueGrossProfit ?? otherRevSales - otherRevCogs;
    const coreNetProfit =
      data.coreNetProfitExOtherRevenue !== undefined &&
      (data.coreNetProfitExOtherRevenue !== 0 || otherRevGp !== 0)
        ? data.coreNetProfitExOtherRevenue
        : data.totalForecastNetProfit - otherRevGp;

    const projects = data.projectBreakdown ?? [];
    const sectors = data.sectorBreakdown ?? [];
    const customers = data.customerBreakdown ?? [];

    const uniqueCustomers = Array.from(new Set(projects.map((p) => p.customer))).sort();
    const uniqueSectors = Array.from(new Set(projects.map((p) => p.sector))).sort();

    const filteredProjects = projects
      .filter((p) => {
        if (customerFilter !== 'ALL' && p.customer !== customerFilter) return false;
        if (sectorFilter !== 'ALL' && p.sector !== sectorFilter) return false;
        if (searchTerm.trim()) {
          const q = searchTerm.trim().toLowerCase();
          return (
            p.projectCode.toLowerCase().includes(q) ||
            p.projectName.toLowerCase().includes(q) ||
            p.customer.toLowerCase().includes(q) ||
            p.sector.toLowerCase().includes(q)
          );
        }
        return true;
      })
      .sort((a, b) => compareProjectCodeAsc(a.projectCode, b.projectCode));

    const filteredSales = filteredProjects.reduce((a, p) => a + p.sales, 0);
    const filteredCogs = filteredProjects.reduce((a, p) => a + p.cogsAndMisc, 0);
    const filteredGp = filteredProjects.reduce((a, p) => a + p.grossProfit, 0);

    const cb = data.costBuckets ?? {
      resources: 0,
      subco: 0,
      materials: 0,
      others: 0,
      misc: totalFcMisc,
      ga: data.totalForecastGa,
    };
    const costItems = [
      { label: 'Resources (Staff)', value: cb.resources, color: 'bg-indigo-500' },
      { label: 'Subcontracting', value: cb.subco, color: 'bg-sky-500' },
      { label: 'Materials', value: cb.materials, color: 'bg-teal-500' },
      { label: 'Other Direct COGS', value: cb.others, color: 'bg-amber-500' },
      { label: 'Direct Misc', value: cb.misc, color: 'bg-orange-500' },
      { label: 'Country G&A', value: cb.ga, color: 'bg-slate-600' },
    ];
    const totalCostAll = costItems.reduce((a, x) => a + x.value, 0);

    const chartPoints = data.monthlySeries.map((m) => {
      if (chartMetric === 'SALES') {
        return { label: m.label, fc: m.forecastSales, act: m.actualSales };
      }
      if (chartMetric === 'COGS') {
        return { label: m.label, fc: m.forecastCogs, act: m.actualCogs };
      }
      if (chartMetric === 'GP') {
        return {
          label: m.label,
          fc: m.forecastSales - m.forecastCogs,
          act: m.actualSales - m.actualCogs,
        };
      }
      return { label: m.label, fc: m.forecastNetProfit, act: m.actualNetProfit };
    });

    const maxChartVal = Math.max(
      1,
      ...chartPoints.flatMap((p) => [Math.abs(p.fc), Math.abs(p.act)]),
    );

    const salesAttainment =
      data.totalForecastSales > 0
        ? Math.min(100, Math.max(0, (data.totalActualSales / data.totalForecastSales) * 100))
        : 0;

    return {
      totalFcDirectCogsMisc,
      totalFcGp,
      totalActGp,
      otherRevSales,
      otherRevCogs,
      otherRevGp,
      coreNetProfit,
      projects,
      sectors,
      customers,
      uniqueCustomers,
      uniqueSectors,
      filteredProjects,
      filteredSales,
      filteredCogs,
      filteredGp,
      costItems,
      totalCostAll,
      chartPoints,
      maxChartVal,
      salesAttainment,
    };
  }, [data, chartMetric, customerFilter, sectorFilter, searchTerm]);

  const handleExportCsv = () => {
    if (!data || !derived) return;
    if (activeTab === 'MONTHLY') {
      downloadCsv(`analysis-${data.countryCode}-${data.fiscalYear}-monthly.csv`, [
        [
          'Month',
          'Fc Sales',
          'Act Sales',
          'Sales Variance',
          'Fc COGS',
          'Act COGS',
          'Fc GP',
          'Act GP',
          'Fc G&A',
          'Act G&A',
          'Fc Net Profit',
          'Act Net Profit',
        ],
        ...data.monthlySeries.map((m) => [
          m.label,
          m.forecastSales,
          m.actualSales,
          m.actualSales - m.forecastSales,
          m.forecastCogs,
          m.actualCogs,
          m.forecastSales - m.forecastCogs,
          m.actualSales - m.actualCogs,
          m.forecastGa,
          m.actualGa,
          m.forecastNetProfit,
          m.actualNetProfit,
        ]),
      ]);
    } else if (activeTab === 'PROJECTS') {
      downloadCsv(`analysis-${data.countryCode}-${data.fiscalYear}-projects.csv`, [
        ['Country', 'Customer', 'Code', 'Project', 'Sector', 'Sales', 'COGS & Misc', 'Gross Profit', 'GM %', '% Sales'],
        ...derived.filteredProjects.map((p) => [
          p.countryCode,
          p.customer,
          p.projectCode,
          p.projectName,
          p.sector,
          p.sales,
          p.cogsAndMisc,
          p.grossProfit,
          p.grossMarginPct !== null ? p.grossMarginPct.toFixed(1) : '',
          p.shareOfSalesPct.toFixed(1),
        ]),
      ]);
    } else {
      downloadCsv(`analysis-${data.countryCode}-${data.fiscalYear}-sectors-customers.csv`, [
        ['Group Type', 'Name', 'Projects', 'Sales', 'COGS & Misc', 'Gross Profit', 'GM %', '% Sales'],
        ...derived.sectors.map((s) => [
          'Sector',
          s.name,
          s.projectCount,
          s.sales,
          s.cogsAndMisc,
          s.grossProfit,
          s.grossMarginPct !== null ? s.grossMarginPct.toFixed(1) : '',
          s.shareOfSalesPct.toFixed(1),
        ]),
        ...derived.customers.map((c) => [
          'Customer',
          c.name,
          c.projectCount,
          c.sales,
          c.cogsAndMisc,
          c.grossProfit,
          c.grossMarginPct !== null ? c.grossMarginPct.toFixed(1) : '',
          c.shareOfSalesPct.toFixed(1),
        ]),
      ]);
    }
  };

  return (
    <div className="space-y-6">
      {/* Header Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="flex items-center gap-2 text-2xl font-semibold text-slate-900">
            <BarChart3 className="h-6 w-6 text-indigo-600" aria-hidden="true" />
            Financial Analysis Center
          </h1>
          <p className="mt-1 text-sm text-slate-600">
            Executive variance, project profitability, sector/customer mix, and 12-month P&amp;L
            analytics.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          {isGlobal && (
            <>
              <label htmlFor="analysis-country" className="text-xs font-medium text-slate-600">
                Scope
              </label>
              <select
                id="analysis-country"
                value={countryCode}
                onChange={(e) => {
                  const val = e.target.value;
                  setCountryCode(val);
                  if (val === 'ALL') setInUsd(true);
                }}
                className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
              >
                <option value="ALL">All Countries (USD)</option>
                {countries.map((c) => (
                  <option key={c.countryCode} value={c.countryCode}>
                    {c.name} ({c.countryCode})
                  </option>
                ))}
              </select>
            </>
          )}

          <label htmlFor="analysis-fy" className="text-xs font-medium text-slate-600">
            Year
          </label>
          <select
            id="analysis-fy"
            value={fiscalYear}
            onChange={(e) => setFiscalYear(Number(e.target.value))}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm"
          >
            <option value={2026}>2026</option>
            <option value={2027}>2027</option>
          </select>

          <button
            type="button"
            disabled={countryCode === 'ALL'}
            onClick={() => setInUsd((prev) => !prev)}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            Currency: {inUsd ? 'USD' : (data?.currencyCode ?? 'Local')}
          </button>

          <button
            type="button"
            disabled={!data}
            onClick={handleExportCsv}
            className="inline-flex items-center gap-1.5 rounded-lg bg-slate-900 px-3 py-1.5 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-50"
          >
            <Download className="h-4 w-4" aria-hidden="true" />
            Export CSV
          </button>
        </div>
      </div>

      {isLoading && <div className="p-6 text-sm text-slate-600">Loading Financial Analysis...</div>}

      {error && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">
          {error instanceof ApiError ? error.message : 'Unable to load Financial Analysis.'}
        </div>
      )}

      {data && derived && (
        <>
          {/* 6 Executive KPI Cards */}
          <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-slate-500">
                Sales ({data.currencyCode})
              </p>
              <p className="mt-1 text-lg font-semibold text-slate-900">
                {fmt(data.totalForecastSales)}
              </p>
              <div className="mt-1.5 flex items-center justify-between text-xs text-slate-600">
                <span>Act: {fmt(data.totalActualSales)}</span>
                <span>{pctStr(data.totalActualSales, data.totalForecastSales)}</span>
              </div>
              <div className="mt-1.5 h-1.5 w-full overflow-hidden rounded-full bg-slate-100">
                <div
                  className="h-full rounded-full bg-indigo-600"
                  style={{ width: `${derived.salesAttainment}%` }}
                />
              </div>
            </div>

            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-slate-500">
                Direct COGS &amp; Misc
              </p>
              <p className="mt-1 text-lg font-semibold text-slate-900">
                {fmt(derived.totalFcDirectCogsMisc)}
              </p>
              <p className="mt-1 text-xs text-slate-600">Act: {fmt(data.totalActualCogs)}</p>
              <p className="mt-0.5 text-xs text-slate-500">
                {pctStr(derived.totalFcDirectCogsMisc, data.totalForecastSales)} of Sales
              </p>
            </div>

            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-slate-500">Gross Profit</p>
              <p className="mt-1 text-lg font-semibold text-emerald-700">
                {fmt(derived.totalFcGp)}
              </p>
              <p className="mt-1 text-xs text-slate-600">Act: {fmt(derived.totalActGp)}</p>
              <p className="mt-0.5 text-xs font-medium text-emerald-700">
                GM: {pctStr(derived.totalFcGp, data.totalForecastSales)}
              </p>
            </div>

            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-slate-500">Country G&amp;A</p>
              <p className="mt-1 text-lg font-semibold text-slate-900">
                {fmt(data.totalForecastGa)}
              </p>
              <p className="mt-1 text-xs text-slate-600">Act: {fmt(data.totalActualGa)}</p>
              <p className="mt-0.5 text-xs text-slate-500">
                Avg/mo: {fmt(data.totalForecastGa / 12)} ({pctStr(data.totalForecastGa, data.totalForecastSales)})
              </p>
            </div>

            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-slate-500">Forecast Net Profit</p>
              <p
                className={`mt-1 text-lg font-semibold ${
                  data.totalForecastNetProfit < 0 ? 'text-rose-700' : 'text-indigo-700'
                }`}
              >
                {fmt(data.totalForecastNetProfit)}
              </p>
              <p className="mt-1 text-xs text-slate-600">Act: {fmt(data.totalActualNetProfit)}</p>
              <p className="mt-0.5 text-xs font-medium text-indigo-700">
                Net Margin: {pctStr(data.totalForecastNetProfit, data.totalForecastSales)}
              </p>
            </div>

            <div className="rounded-xl border border-amber-200 bg-amber-50/40 p-4 shadow-sm">
              <p className="text-xs font-medium uppercase text-amber-800">
                Core Net (Excl. Other Rev)
              </p>
              <p
                className={`mt-1 text-lg font-semibold ${
                  derived.coreNetProfit < 0 ? 'text-rose-700' : 'text-slate-900'
                }`}
              >
                {fmt(derived.coreNetProfit)}
              </p>
              <p className="mt-1 text-xs text-amber-800">
                Other Rev GP: {fmt(derived.otherRevGp)}
              </p>
              <p className="mt-0.5 text-xs text-slate-600">
                Other Sales: {fmt(derived.otherRevSales)}
              </p>
            </div>
          </div>

          {/* Visual Charts Row */}
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
            {/* 12-Month Grouped Bar Chart */}
            <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm lg:col-span-2">
              <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
                <div>
                  <h2 className="text-base font-semibold text-slate-900">
                    12-Month Forecast vs. Actuals Trend ({data.currencyCode})
                  </h2>
                  <p className="text-xs text-slate-500">
                    Indigo = Forecast • Emerald = Actuals
                  </p>
                </div>

                <div role="group" aria-label="Chart metric" className="flex rounded-lg border border-slate-200 bg-slate-50 p-0.5 text-xs">
                  {(
                    [
                      ['SALES', 'Sales'],
                      ['COGS', 'COGS'],
                      ['GP', 'Gross Profit'],
                      ['NET', 'Net Profit'],
                    ] as const
                  ).map(([k, lbl]) => (
                    <button
                      key={k}
                      type="button"
                      onClick={() => setChartMetric(k)}
                      className={`rounded-md px-2.5 py-1 font-medium transition ${
                        chartMetric === k
                          ? 'bg-indigo-600 text-white shadow-sm'
                          : 'text-slate-700 hover:bg-white'
                      }`}
                    >
                      {lbl}
                    </button>
                  ))}
                </div>
              </div>

              <div className="w-full overflow-x-auto">
                <svg
                  viewBox="0 0 720 210"
                  className="h-52 w-full min-w-[520px]"
                  role="img"
                  aria-label="12-month forecast versus actuals bar chart"
                >
                  {[0.25, 0.5, 0.75, 1].map((ratio) => {
                    const y = 175 - ratio * 150;
                    return (
                      <g key={ratio}>
                        <line x1={35} y1={y} x2={710} y2={y} stroke="#e2e8f0" strokeDasharray="3 3" />
                        <text x={30} y={y + 3} textAnchor="end" fontSize="9" fill="#64748b">
                          {Math.round((derived.maxChartVal * ratio) / 1_000_000)}M
                        </text>
                      </g>
                    );
                  })}
                  <line x1={35} y1={175} x2={710} y2={175} stroke="#94a3b8" />
                  {derived.chartPoints.map((pt, idx) => {
                    const groupX = 48 + idx * 55;
                    const fcH = Math.max(2, (Math.abs(pt.fc) / derived.maxChartVal) * 150);
                    const actH =
                      pt.act !== 0 ? Math.max(2, (Math.abs(pt.act) / derived.maxChartVal) * 150) : 0;
                    return (
                      <g key={pt.label}>
                        <rect
                          x={groupX}
                          y={175 - fcH}
                          width={18}
                          height={fcH}
                          rx={3}
                          fill={pt.fc < 0 ? '#f43f5e' : '#4f46e5'}
                        >
                          <title>{`${pt.label} Forecast: ${fmt(pt.fc)}`}</title>
                        </rect>
                        {actH > 0 && (
                          <rect
                            x={groupX + 21}
                            y={175 - actH}
                            width={18}
                            height={actH}
                            rx={3}
                            fill={pt.act < 0 ? '#e11d48' : '#10b981'}
                          >
                            <title>{`${pt.label} Actual: ${fmt(pt.act)}`}</title>
                          </rect>
                        )}
                        <text
                          x={groupX + 18}
                          y={192}
                          textAnchor="middle"
                          fontSize="10"
                          fill="#475569"
                        >
                          {pt.label}
                        </text>
                      </g>
                    );
                  })}
                </svg>
              </div>
            </section>

            {/* Cost Structure & Top Customers */}
            <section className="space-y-5 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
              <div>
                <h2 className="text-base font-semibold text-slate-900">
                  Cost Composition (Forecast)
                </h2>
                <div className="mt-3 space-y-2.5">
                  {derived.costItems.map((item) => {
                    const share =
                      derived.totalCostAll > 0 ? (item.value / derived.totalCostAll) * 100 : 0;
                    return (
                      <div key={item.label}>
                        <div className="flex justify-between text-xs">
                          <span className="font-medium text-slate-700">{item.label}</span>
                          <span className="font-mono text-slate-600">
                            {fmt(item.value)} ({share.toFixed(1)}%)
                          </span>
                        </div>
                        <div className="mt-1 h-2 w-full overflow-hidden rounded-full bg-slate-100">
                          <div
                            className={`h-full rounded-full ${item.color}`}
                            style={{ width: `${Math.min(100, share)}%` }}
                          />
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>

              {derived.customers.length > 0 && (
                <div className="border-t border-slate-100 pt-4">
                  <h3 className="text-sm font-semibold text-slate-900">Top Customers by Sales</h3>
                  <div className="mt-2.5 space-y-2">
                    {derived.customers.slice(0, 5).map((c) => (
                      <div key={c.name} className="flex items-center justify-between text-xs">
                        <span className="truncate font-medium text-slate-700">{c.name}</span>
                        <span className="font-mono text-slate-800">
                          {fmt(c.sales)} ({c.shareOfSalesPct.toFixed(1)}%)
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </section>
          </div>

          {/* 3-Tab Analytical Tables */}
          <section className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 pb-3">
              <div role="tablist" aria-label="Financial analysis views" className="flex flex-wrap gap-1.5">
                {(
                  [
                    ['MONTHLY', 'Monthly Fc vs. Actual'],
                    ['PROJECTS', `Project Profitability (${derived.projects.length})`],
                    ['GROUPS', 'By Sector & Customer'],
                  ] as const
                ).map(([key, label]) => (
                  <button
                    key={key}
                    type="button"
                    role="tab"
                    aria-selected={activeTab === key}
                    onClick={() => setActiveTab(key)}
                    className={`rounded-lg px-3 py-1.5 text-xs font-medium transition ${
                      activeTab === key
                        ? 'bg-indigo-600 text-white'
                        : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                    }`}
                  >
                    {label}
                  </button>
                ))}
              </div>

              {activeTab === 'PROJECTS' && (
                <div className="flex flex-wrap items-center gap-2 text-xs">
                  <div className="relative">
                    <Search className="pointer-events-none absolute left-2.5 top-2 h-3.5 w-3.5 text-slate-400" />
                    <input
                      type="text"
                      value={searchTerm}
                      onChange={(e) => setSearchTerm(e.target.value)}
                      placeholder="Search project..."
                      aria-label="Search project"
                      className="rounded-lg border border-slate-300 py-1.5 pl-8 pr-2.5 text-xs"
                    />
                  </div>
                  <select
                    aria-label="Filter by customer"
                    value={customerFilter}
                    onChange={(e) => setCustomerFilter(e.target.value)}
                    className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                  >
                    <option value="ALL">All Customers</option>
                    {derived.uniqueCustomers.map((c) => (
                      <option key={c} value={c}>
                        {c}
                      </option>
                    ))}
                  </select>
                  <select
                    aria-label="Filter by sector"
                    value={sectorFilter}
                    onChange={(e) => setSectorFilter(e.target.value)}
                    className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                  >
                    <option value="ALL">All Sectors</option>
                    {derived.uniqueSectors.map((s) => (
                      <option key={s} value={s}>
                        {s}
                      </option>
                    ))}
                  </select>
                </div>
              )}
            </div>

            {activeTab === 'MONTHLY' && (
              <div className="overflow-x-auto">
                <table className="min-w-full divide-y divide-slate-200 text-xs">
                  <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                    <tr>
                      <th className="px-2.5 py-2">Month</th>
                      <th className="px-2.5 py-2 text-right">Fc Sales</th>
                      <th className="px-2.5 py-2 text-right">Act Sales</th>
                      <th className="px-2.5 py-2 text-right">Sales Var</th>
                      <th className="px-2.5 py-2 text-right">Fc COGS</th>
                      <th className="px-2.5 py-2 text-right">Act COGS</th>
                      <th className="px-2.5 py-2 text-right">Fc GP</th>
                      <th className="px-2.5 py-2 text-right">Act GP</th>
                      <th className="px-2.5 py-2 text-right">Fc G&amp;A</th>
                      <th className="px-2.5 py-2 text-right">Act G&amp;A</th>
                      <th className="px-2.5 py-2 text-right">Fc Net</th>
                      <th className="px-2.5 py-2 text-right">Act Net</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 font-mono">
                    {data.monthlySeries.map((m) => {
                      const salesVar = m.actualSales - m.forecastSales;
                      const fcGp = m.forecastSales - m.forecastCogs;
                      const actGp = m.actualSales - m.actualCogs;
                      return (
                        <tr key={m.monthIndex} className="hover:bg-slate-50">
                          <td className="px-2.5 py-2 font-sans font-medium text-slate-900">
                            {m.label}
                          </td>
                          <td className="px-2.5 py-2 text-right">{fmt(m.forecastSales)}</td>
                          <td className="px-2.5 py-2 text-right text-indigo-700">
                            {fmt(m.actualSales)}
                          </td>
                          <td
                            className={`px-2.5 py-2 text-right ${
                              salesVar >= 0 ? 'text-emerald-700' : 'text-rose-600'
                            }`}
                          >
                            {fmtSigned(salesVar)}
                          </td>
                          <td className="px-2.5 py-2 text-right">{fmt(m.forecastCogs)}</td>
                          <td className="px-2.5 py-2 text-right">{fmt(m.actualCogs)}</td>
                          <td className="px-2.5 py-2 text-right">{fmt(fcGp)}</td>
                          <td className="px-2.5 py-2 text-right">{fmt(actGp)}</td>
                          <td className="px-2.5 py-2 text-right">{fmt(m.forecastGa)}</td>
                          <td className="px-2.5 py-2 text-right">{fmt(m.actualGa)}</td>
                          <td className="px-2.5 py-2 text-right font-semibold">
                            {fmt(m.forecastNetProfit)}
                          </td>
                          <td className="px-2.5 py-2 text-right font-semibold text-emerald-700">
                            {fmt(m.actualNetProfit)}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                  <tfoot className="bg-slate-100 font-mono text-xs font-semibold text-slate-900">
                    <tr>
                      <td className="px-2.5 py-2.5 font-sans">FY TOTAL</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalForecastSales)}</td>
                      <td className="px-2.5 py-2.5 text-right text-indigo-700">
                        {fmt(data.totalActualSales)}
                      </td>
                      <td
                        className={`px-2.5 py-2.5 text-right ${
                          data.totalActualSales - data.totalForecastSales >= 0
                            ? 'text-emerald-700'
                            : 'text-rose-600'
                        }`}
                      >
                        {fmtSigned(data.totalActualSales - data.totalForecastSales)}
                      </td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalForecastCogs)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalActualCogs)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(derived.totalFcGp)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(derived.totalActGp)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalForecastGa)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalActualGa)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(data.totalForecastNetProfit)}</td>
                      <td className="px-2.5 py-2.5 text-right text-emerald-700">
                        {fmt(data.totalActualNetProfit)}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            )}

            {activeTab === 'PROJECTS' && (
              <div className="overflow-x-auto">
                <table className="min-w-full divide-y divide-slate-200 text-xs">
                  <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                    <tr>
                      {countryCode === 'ALL' && <th className="px-2.5 py-2">Country</th>}
                      <th className="px-2.5 py-2">Customer</th>
                      <th className="px-2.5 py-2">Code</th>
                      <th className="px-2.5 py-2">Project</th>
                      <th className="px-2.5 py-2">Sector</th>
                      <th className="px-2.5 py-2 text-right">Sales</th>
                      <th className="px-2.5 py-2 text-right">COGS &amp; Misc</th>
                      <th className="px-2.5 py-2 text-right">Gross Profit</th>
                      <th className="px-2.5 py-2 text-right">GM %</th>
                      <th className="px-2.5 py-2 text-right">% Sales</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {derived.filteredProjects.map((p) => (
                      <tr key={`${p.countryCode}-${p.projectCode}`} className="hover:bg-slate-50">
                        {countryCode === 'ALL' && (
                          <td className="px-2.5 py-2 font-mono font-medium text-slate-600">
                            {p.countryCode}
                          </td>
                        )}
                        <td className="px-2.5 py-2 text-slate-600">{p.customer}</td>
                        <td className="px-2.5 py-2 font-mono font-medium text-slate-800">
                          {p.projectCode}
                        </td>
                        <td className="px-2.5 py-2 font-medium text-slate-900">{p.projectName}</td>
                        <td className="px-2.5 py-2">
                          <span className="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] text-slate-700">
                            {p.sector}
                          </span>
                        </td>
                        <td className="px-2.5 py-2 text-right font-mono">{fmt(p.sales)}</td>
                        <td className="px-2.5 py-2 text-right font-mono">{fmt(p.cogsAndMisc)}</td>
                        <td className="px-2.5 py-2 text-right font-mono font-semibold">
                          <span
                            className={`inline-flex items-center gap-1 ${
                              p.grossProfit < 0 ? 'text-rose-700' : 'text-emerald-700'
                            }`}
                          >
                            {p.grossProfit < 0 ? (
                              <TrendingDown className="h-3 w-3" aria-hidden="true" />
                            ) : (
                              <TrendingUp className="h-3 w-3" aria-hidden="true" />
                            )}
                            {fmt(p.grossProfit)}
                          </span>
                        </td>
                        <td className="px-2.5 py-2 text-right font-mono text-slate-700">
                          {p.grossMarginPct !== null ? `${p.grossMarginPct.toFixed(1)}%` : '—'}
                        </td>
                        <td className="px-2.5 py-2 text-right font-mono text-slate-600">
                          {p.shareOfSalesPct.toFixed(1)}%
                        </td>
                      </tr>
                    ))}
                    {(derived.otherRevSales !== 0 || derived.otherRevCogs !== 0) &&
                      customerFilter === 'ALL' &&
                      sectorFilter === 'ALL' &&
                      !searchTerm.trim() && (
                        <tr className="bg-amber-50/50">
                          {countryCode === 'ALL' && <td className="px-2.5 py-2">—</td>}
                          <td className="px-2.5 py-2 text-amber-800">Other</td>
                          <td className="px-2.5 py-2 font-mono font-medium text-amber-800">
                            OTHER-REV
                          </td>
                          <td className="px-2.5 py-2 font-semibold text-slate-900">Other Revenue</td>
                          <td className="px-2.5 py-2">
                            <span className="rounded bg-amber-100 px-1.5 py-0.5 font-mono text-[11px] text-amber-800">
                              Others
                            </span>
                          </td>
                          <td className="px-2.5 py-2 text-right font-mono">
                            {fmt(derived.otherRevSales)}
                          </td>
                          <td className="px-2.5 py-2 text-right font-mono">
                            {fmt(derived.otherRevCogs)}
                          </td>
                          <td className="px-2.5 py-2 text-right font-mono font-semibold text-emerald-700">
                            {fmt(derived.otherRevGp)}
                          </td>
                          <td className="px-2.5 py-2 text-right font-mono">
                            {pctStr(derived.otherRevGp, derived.otherRevSales)}
                          </td>
                          <td className="px-2.5 py-2 text-right font-mono">
                            {pctStr(derived.otherRevSales, data.totalForecastSales)}
                          </td>
                        </tr>
                      )}
                  </tbody>
                  <tfoot className="bg-slate-100 font-mono text-xs font-semibold text-slate-900">
                    <tr>
                      <td colSpan={countryCode === 'ALL' ? 5 : 4} className="px-2.5 py-2.5 font-sans">
                        FILTERED PROJECTS TOTAL
                      </td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(derived.filteredSales)}</td>
                      <td className="px-2.5 py-2.5 text-right">{fmt(derived.filteredCogs)}</td>
                      <td className="px-2.5 py-2.5 text-right text-emerald-700">
                        {fmt(derived.filteredGp)}
                      </td>
                      <td className="px-2.5 py-2.5 text-right">
                        {pctStr(derived.filteredGp, derived.filteredSales)}
                      </td>
                      <td className="px-2.5 py-2.5 text-right">
                        {pctStr(derived.filteredSales, data.totalForecastSales)}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            )}

            {activeTab === 'GROUPS' && (
              <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
                <div>
                  <h3 className="mb-2.5 text-sm font-semibold text-slate-900">
                    Performance by Sector
                  </h3>
                  <div className="overflow-x-auto rounded-lg border border-slate-200">
                    <table className="min-w-full divide-y divide-slate-200 text-xs">
                      <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                        <tr>
                          <th className="px-2.5 py-2">Sector</th>
                          <th className="px-2.5 py-2 text-right">#</th>
                          <th className="px-2.5 py-2 text-right">Sales</th>
                          <th className="px-2.5 py-2 text-right">GP</th>
                          <th className="px-2.5 py-2 text-right">GM %</th>
                          <th className="px-2.5 py-2 text-right">Share</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-slate-100">
                        {derived.sectors.map((s) => (
                          <tr key={s.name} className="hover:bg-slate-50">
                            <td className="px-2.5 py-2 font-medium text-slate-900">{s.name}</td>
                            <td className="px-2.5 py-2 text-right font-mono">{s.projectCount}</td>
                            <td className="px-2.5 py-2 text-right font-mono">{fmt(s.sales)}</td>
                            <td className="px-2.5 py-2 text-right font-mono font-semibold text-emerald-700">
                              {fmt(s.grossProfit)}
                            </td>
                            <td className="px-2.5 py-2 text-right font-mono">
                              {s.grossMarginPct !== null ? `${s.grossMarginPct.toFixed(1)}%` : '—'}
                            </td>
                            <td className="px-2.5 py-2 text-right font-mono">
                              {s.shareOfSalesPct.toFixed(1)}%
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>

                <div>
                  <h3 className="mb-2.5 text-sm font-semibold text-slate-900">
                    Performance by Customer
                  </h3>
                  <div className="overflow-x-auto rounded-lg border border-slate-200">
                    <table className="min-w-full divide-y divide-slate-200 text-xs">
                      <thead className="bg-slate-50 text-left font-semibold uppercase text-slate-600">
                        <tr>
                          <th className="px-2.5 py-2">Customer</th>
                          <th className="px-2.5 py-2 text-right">#</th>
                          <th className="px-2.5 py-2 text-right">Sales</th>
                          <th className="px-2.5 py-2 text-right">GP</th>
                          <th className="px-2.5 py-2 text-right">GM %</th>
                          <th className="px-2.5 py-2 text-right">Share</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-slate-100">
                        {derived.customers.map((c) => (
                          <tr key={c.name} className="hover:bg-slate-50">
                            <td className="px-2.5 py-2 font-medium text-slate-900">{c.name}</td>
                            <td className="px-2.5 py-2 text-right font-mono">{c.projectCount}</td>
                            <td className="px-2.5 py-2 text-right font-mono">{fmt(c.sales)}</td>
                            <td className="px-2.5 py-2 text-right font-mono font-semibold text-emerald-700">
                              {fmt(c.grossProfit)}
                            </td>
                            <td className="px-2.5 py-2 text-right font-mono">
                              {c.grossMarginPct !== null ? `${c.grossMarginPct.toFixed(1)}%` : '—'}
                            </td>
                            <td className="px-2.5 py-2 text-right font-mono">
                              {c.shareOfSalesPct.toFixed(1)}%
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              </div>
            )}
          </section>
        </>
      )}
    </div>
  );
}
