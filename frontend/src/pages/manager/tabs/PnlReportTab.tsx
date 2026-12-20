import { Lock } from 'lucide-react';
import { useMemo, useState } from 'react';
import { FormattedNumberInput } from '../../../components/common/FormattedNumberInput';
import {
  MONTHS,
  compareProjectCodeAsc,
  formatMoney,
  type ForecastWorkspaceDto,
  type OtherExpensesBreakdownDto,
  type OtherRevenueDto,
} from '../../../types/forecast';

function sumArr(arr: number[]): number {
  return arr.reduce((a, b) => a + b, 0);
}

interface PnlReportTabProps {
  workspace: ForecastWorkspaceDto;
  canEdit?: boolean;
  onChangeOtherRevenue?: (next: OtherRevenueDto) => void;
  onChangeOtherExpensesBreakdown?: (next: OtherExpensesBreakdownDto) => void;
}

export function PnlReportTab({
  workspace,
  canEdit = false,
  onChangeOtherRevenue,
  onChangeOtherExpensesBreakdown,
}: PnlReportTabProps) {
  const [inUsd, setInUsd] = useState(false);

  const fxDivisor = inUsd && workspace.taxFx.fxRateToUsd > 0 ? workspace.taxFx.fxRateToUsd : 1;
  const currency = inUsd ? 'USD' : workspace.currencyCode;
  const decimals = inUsd ? 0 : workspace.currencyDecimals;

  const fmtCell = (v: number) =>
    Math.round(v / fxDivisor).toLocaleString('en-US');

  const fmtTotal = (v: number) =>
    formatMoney(v / fxDivisor, currency, decimals);

  const calc = useMemo(() => {
    const monthlySales = new Array<number>(12).fill(0);
    const monthlyDirectCogs = new Array<number>(12).fill(0);
    const monthlyDirectMisc = new Array<number>(12).fill(0);
    const monthlyTotalCogsAndMisc = new Array<number>(12).fill(0);
    const monthlyGp = new Array<number>(12).fill(0);

    const sortedProjects = [...workspace.projects].sort((a, b) =>
      compareProjectCodeAsc(a.code, b.code),
    );

    const projectRows = sortedProjects.map((p) => {
      const m = workspace.projectMetricsByProjectId[p.id];
      const sales = m ? m.salesLocal : new Array<number>(12).fill(0);
      const cogsOnly = m ? m.totalCogsLocal : new Array<number>(12).fill(0);
      const misc = m ? m.miscLocal : new Array<number>(12).fill(0);
      const cogsAndMisc = m ? m.totalDirectCogsAndMiscLocal : new Array<number>(12).fill(0);
      const gp = MONTHS.map((_, i) => (sales[i] ?? 0) - (cogsAndMisc[i] ?? 0));

      for (let i = 0; i < 12; i++) {
        monthlySales[i] += sales[i] ?? 0;
        monthlyDirectCogs[i] += cogsOnly[i] ?? 0;
        monthlyDirectMisc[i] += misc[i] ?? 0;
        monthlyTotalCogsAndMisc[i] += cogsAndMisc[i] ?? 0;
        monthlyGp[i] += gp[i] ?? 0;
      }

      const fySales = sumArr(sales);
      const fyCogsAndMisc = sumArr(cogsAndMisc);
      const fyGp = fySales - fyCogsAndMisc;
      const gmPct = fySales > 0 ? (fyGp / fySales) * 100 : null;

      return {
        project: p,
        sales,
        cogsAndMisc,
        gp,
        fySales,
        fyCogsAndMisc,
        fyGp,
        gmPct,
      };
    });

    const otherSales = workspace.otherRevenue?.salesLocal ?? new Array<number>(12).fill(0);
    const otherCogs = workspace.otherRevenue?.cogsLocal ?? new Array<number>(12).fill(0);
    const otherGp = MONTHS.map((_, i) => (otherSales[i] ?? 0) - (otherCogs[i] ?? 0));

    for (let i = 0; i < 12; i++) {
      monthlySales[i] += otherSales[i] ?? 0;
      monthlyDirectCogs[i] += otherCogs[i] ?? 0;
      monthlyTotalCogsAndMisc[i] += otherCogs[i] ?? 0;
      monthlyGp[i] += otherGp[i] ?? 0;
    }

    // Country G&A (Expense lines + GA-allocated staff, per BR-09)
    const monthlyGa = new Array<number>(12).fill(0);
    for (const ga of workspace.gaLines) {
      const isExp = ga.category.trim().toLowerCase().replace(/\s+/g, ' ') === 'consultancy expat';
      for (let i = 0; i < 12; i++) {
        monthlyGa[i] += isExp ? 0.03 * monthlySales[i] : (ga.monthlyAmountLocal[i] ?? 0);
      }
    }
    for (const r of workspace.resourceLines) {
      if (r.allocationType !== 'GA') continue;
      const start = Math.max(0, Math.min(11, r.startMonth));
      const end = Math.max(start, Math.min(11, r.endMonth));
      const base = r.netSalaryLocal + r.salaryTaxLocal + r.socInsEmpLocal + r.socInsCoLocal;
      for (let i = 0; i < 12; i++) {
        if (i >= start && i <= end) monthlyGa[i] += base;
        if (r.trainingMonth === i) monthlyGa[i] += r.trainingAmountLocal;
        if (r.coursesMonth === i) monthlyGa[i] += r.coursesAmountLocal;
      }
    }

    const monthlyEbitda = MONTHS.map((_, i) => monthlyGp[i] - monthlyGa[i]);
    const depreciationExpenses =
      workspace.otherExpensesBreakdown?.depreciationExpensesLocal ??
      workspace.otherExpensesLocal ??
      new Array<number>(12).fill(0);
    const exchangeGainLoss =
      workspace.otherExpensesBreakdown?.exchangeGainLossLocal ?? new Array<number>(12).fill(0);
    const interestExpense =
      workspace.otherExpensesBreakdown?.interestExpenseLocal ?? new Array<number>(12).fill(0);

    const monthlyOtherExpenses = MONTHS.map(
      (_, i) =>
        (depreciationExpenses[i] ?? 0) +
        (exchangeGainLoss[i] ?? 0) +
        (interestExpense[i] ?? 0),
    );
    const monthlyNetProfit = MONTHS.map(
      (_, i) => monthlyEbitda[i] - (monthlyOtherExpenses[i] ?? 0),
    );

    const totalSales = sumArr(monthlySales);
    const totalDirectCogs = sumArr(monthlyDirectCogs);
    const totalDirectMisc = sumArr(monthlyDirectMisc);
    const totalCogsAndMisc = sumArr(monthlyTotalCogsAndMisc);
    const totalGp = sumArr(monthlyGp);
    const totalGa = sumArr(monthlyGa);
    const totalEbitda = sumArr(monthlyEbitda);
    const totalDepreciation = sumArr(depreciationExpenses);
    const totalExchange = sumArr(exchangeGainLoss);
    const totalInterest = sumArr(interestExpense);
    const totalOtherExpenses = sumArr(monthlyOtherExpenses);
    const totalNetProfit = sumArr(monthlyNetProfit);

    return {
      projectRows,
      otherSales,
      otherCogs,
      otherGp,
      fyOtherSales: sumArr(otherSales),
      fyOtherCogs: sumArr(otherCogs),
      fyOtherGp: sumArr(otherGp),
      monthlySales,
      monthlyDirectCogs,
      monthlyDirectMisc,
      monthlyTotalCogsAndMisc,
      monthlyGp,
      monthlyGa,
      monthlyEbitda,
      depreciationExpenses,
      exchangeGainLoss,
      interestExpense,
      monthlyOtherExpenses,
      monthlyNetProfit,
      totalSales,
      totalDirectCogs,
      totalDirectMisc,
      totalCogsAndMisc,
      totalGp,
      totalGa,
      totalEbitda,
      totalDepreciation,
      totalExchange,
      totalInterest,
      totalOtherExpenses,
      totalNetProfit,
    };
  }, [workspace]);

  const pct = (num: number, den: number) => (den > 0 ? `${((num / den) * 100).toFixed(1)}%` : '—');

  const editableOther = Boolean(canEdit && onChangeOtherRevenue && !inUsd);

  const updateOtherMonth = (kind: 'salesLocal' | 'cogsLocal', monthIdx: number, val: number) => {
    if (!onChangeOtherRevenue) return;
    const baseSales = [...calc.otherSales];
    const baseCogs = [...calc.otherCogs];
    if (kind === 'salesLocal') baseSales[monthIdx] = val;
    else baseCogs[monthIdx] = val;
    onChangeOtherRevenue({ salesLocal: baseSales, cogsLocal: baseCogs });
  };

  const renderProjectSection = (
    title: string,
    totalLabel: string,
    getRowVals: (r: (typeof calc.projectRows)[number]) => number[],
    getRowFy: (r: (typeof calc.projectRows)[number]) => number,
    totalMonthly: number[],
    totalFy: number,
    accentClass: string,
    otherRow?: {
      label: string;
      vals: number[];
      fy: number;
      editKind?: 'salesLocal' | 'cogsLocal';
    },
    showMarginFooter?: { label: string; monthlyNumerators: number[]; fyNumerator: number },
  ) => (
    <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <h3 className="text-base font-semibold text-slate-900">{title}</h3>
      <div className="max-h-[55vh] overflow-auto rounded-lg border border-slate-200">
        <table className="w-full border-separate border-spacing-0 text-left text-xs">
          <thead className="sticky top-0 z-30 bg-slate-50 text-slate-600">
            <tr>
              <th className="sticky left-0 z-40 w-[110px] min-w-[110px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                Customer
              </th>
              <th className="sticky left-[110px] z-40 w-[95px] min-w-[95px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                Project ID
              </th>
              <th className="sticky left-[205px] z-40 w-[190px] min-w-[190px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                Project
              </th>
              {MONTHS.map((m) => (
                <th
                  key={m}
                  className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right"
                >
                  {m}
                </th>
              ))}
              <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                FY Total
              </th>
            </tr>
          </thead>
          <tbody>
            {calc.projectRows.map((row) => {
              const vals = getRowVals(row);
              const fy = getRowFy(row);
              return (
                <tr key={row.project.id} className="hover:bg-slate-50/60">
                  <td className="sticky left-0 z-20 w-[110px] min-w-[110px] border-b border-slate-100 bg-white px-2 py-1.5 text-slate-600">
                    {row.project.customer}
                  </td>
                  <td className="sticky left-[110px] z-20 w-[95px] min-w-[95px] border-b border-slate-100 bg-white px-2 py-1.5 font-mono font-medium">
                    {row.project.code}
                  </td>
                  <td className="sticky left-[205px] z-20 w-[190px] min-w-[190px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 font-medium text-slate-900">
                    {row.project.name}
                  </td>
                  {vals.map((v, i) => (
                    <td
                      key={i}
                      className={`border-b border-slate-100 px-2 py-1.5 text-right font-mono ${
                        v < 0 ? 'text-rose-600' : 'text-slate-800'
                      }`}
                    >
                      {fmtCell(v)}
                    </td>
                  ))}
                  <td
                    className={`border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold ${
                      fy < 0 ? 'text-rose-700' : 'text-slate-900'
                    }`}
                  >
                    {fmtTotal(fy)}
                  </td>
                </tr>
              );
            })}
            {otherRow && (
              <tr className="bg-amber-50/40 hover:bg-amber-50/70">
                <td className="sticky left-0 z-20 w-[110px] min-w-[110px] border-b border-slate-100 bg-amber-50/95 px-2 py-1.5 text-slate-600">
                  Other
                </td>
                <td className="sticky left-[110px] z-20 w-[95px] min-w-[95px] border-b border-slate-100 bg-amber-50/95 px-2 py-1.5 font-mono font-medium text-amber-800">
                  OTHER-REV
                </td>
                <td className="sticky left-[205px] z-20 w-[190px] min-w-[190px] border-b border-r-2 border-slate-200 bg-amber-50/95 px-2 py-1.5 font-semibold text-slate-900">
                  {otherRow.label}
                </td>
                {otherRow.vals.map((v, i) => (
                  <td
                    key={i}
                    className={`border-b border-slate-100 px-1.5 py-1 text-right font-mono ${
                      v < 0 ? 'text-rose-600' : 'text-slate-800'
                    }`}
                  >
                    {otherRow.editKind && editableOther ? (
                      <FormattedNumberInput
                        aria-label={`${otherRow.label} ${MONTHS[i]}`}
                        value={v}
                        onChange={(nextVal) => updateOtherMonth(otherRow.editKind!, i, nextVal)}
                        className="w-24 rounded border border-amber-300 bg-white px-1.5 py-0.5 text-right font-mono text-xs text-slate-900 focus:border-indigo-500 focus:outline-none"
                      />
                    ) : (
                      <span className="px-0.5">{fmtCell(v)}</span>
                    )}
                  </td>
                ))}
                <td
                  className={`border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold ${
                    otherRow.fy < 0 ? 'text-rose-700' : 'text-slate-900'
                  }`}
                >
                  {fmtTotal(otherRow.fy)}
                </td>
              </tr>
            )}
          </tbody>
          <tfoot className="sticky bottom-0 z-30 font-mono text-xs">
            <tr className={`font-semibold ${accentClass}`}>
              <td
                colSpan={3}
                className={`sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 px-2 py-2 font-sans ${accentClass}`}
              >
                {totalLabel}
              </td>
              {totalMonthly.map((v, i) => (
                <td key={i} className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  {fmtCell(v)}
                </td>
              ))}
              <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                {fmtTotal(totalFy)}
              </td>
            </tr>
            {showMarginFooter && (
              <tr className="bg-slate-50 font-medium text-slate-700">
                <td
                  colSpan={3}
                  className="sticky left-0 z-40 border-t border-r-2 border-slate-200 bg-slate-50 px-2 py-1.5 font-sans"
                >
                  {showMarginFooter.label}
                </td>
                {showMarginFooter.monthlyNumerators.map((num, i) => (
                  <td key={i} className="border-t border-slate-200 bg-slate-50 px-2 py-1.5 text-right">
                    {pct(num, calc.monthlySales[i])}
                  </td>
                ))}
                <td className="border-t border-slate-200 bg-slate-50 px-2 py-1.5 text-right">
                  {pct(showMarginFooter.fyNumerator, calc.totalSales)}
                </td>
              </tr>
            )}
          </tfoot>
        </table>
      </div>
    </section>
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
        <div>
          <h2 className="flex items-center gap-2 text-lg font-semibold text-slate-900">
            <span>
              Forecast P&amp;L Report — {workspace.countryName} ({workspace.fiscalYear})
            </span>
            <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-700">
              <Lock className="h-3 w-3" aria-hidden="true" />
              Read-Only • Auto-Calculated
            </span>
          </h2>
          <p className="mt-0.5 text-xs text-slate-500">
            Live consolidated Profit &amp; Loss statement calculated from Sales, COGS &amp; Misc,
            and Country G&amp;A (BR-09 / BR-18).
          </p>
        </div>

        <button
          type="button"
          onClick={() => setInUsd((prev) => !prev)}
          className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
        >
          Currency: {inUsd ? `USD (FX ${workspace.taxFx.fxRateToUsd})` : workspace.currencyCode}
        </button>
      </div>

      <section className="grid gap-3.5 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs text-slate-500">Forecasted Sales</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{fmtTotal(calc.totalSales)}</p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs text-slate-500">Direct COGS &amp; Misc</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {fmtTotal(calc.totalCogsAndMisc)}
          </p>
          <p className="text-xs text-slate-500">
            {pct(calc.totalCogsAndMisc, calc.totalSales)} of Sales
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs text-slate-500">Gross Profit</p>
          <p className="mt-1 text-lg font-semibold text-emerald-700">{fmtTotal(calc.totalGp)}</p>
          <p className="text-xs text-emerald-700">
            GM: {pct(calc.totalGp, calc.totalSales)}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs text-slate-500">Country G&amp;A</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">{fmtTotal(calc.totalGa)}</p>
          <p className="text-xs text-slate-500">
            {pct(calc.totalGa, calc.totalSales)} of Sales
          </p>
        </div>
        <div className="rounded-xl border border-teal-200 bg-teal-50/40 p-4 shadow-sm">
          <p className="text-xs text-teal-800">Forecasted EBITDA</p>
          <p
            className={`mt-1 text-lg font-semibold ${
              calc.totalEbitda < 0 ? 'text-rose-700' : 'text-teal-800'
            }`}
          >
            {fmtTotal(calc.totalEbitda)}
          </p>
          <p className="text-xs text-teal-700">
            EBITDA Margin: {pct(calc.totalEbitda, calc.totalSales)}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
          <p className="text-xs text-slate-500">Forecasted Net Profit</p>
          <p
            className={`mt-1 text-lg font-semibold ${
              calc.totalNetProfit < 0 ? 'text-rose-700' : 'text-indigo-700'
            }`}
          >
            {fmtTotal(calc.totalNetProfit)}
          </p>
          <p className="text-xs text-indigo-700">
            Net Margin: {pct(calc.totalNetProfit, calc.totalSales)}
          </p>
        </div>
      </section>

      {/* Consolidated Country P&L Summary */}
      <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <h3 className="text-base font-semibold text-slate-900">
          Consolidated Country P&amp;L Summary ({currency})
        </h3>
        <div className="overflow-x-auto rounded-lg border border-slate-200">
          <table className="w-full border-separate border-spacing-0 text-left text-xs">
            <thead className="bg-slate-50 text-slate-600">
              <tr>
                <th className="sticky left-0 z-20 min-w-[230px] border-b border-r-2 border-slate-200 bg-slate-50 px-3 py-2.5">
                  P&amp;L Line
                </th>
                {MONTHS.map((m) => (
                  <th key={m} className="border-b border-slate-200 px-2 py-2.5 text-right">
                    {m}
                  </th>
                ))}
                <th className="border-b border-slate-200 px-3 py-2.5 text-right">FY Total</th>
                <th className="border-b border-slate-200 px-2 py-2.5 text-right">% Sales</th>
              </tr>
            </thead>
            <tbody className="font-mono">
              <tr className="bg-slate-50/70 font-semibold text-slate-900">
                <td className="sticky left-0 z-10 border-b border-r-2 border-slate-200 bg-slate-50 px-3 py-2 font-sans">
                  TOTAL FORECASTED SALES
                </td>
                {calc.monthlySales.map((v, i) => (
                  <td key={i} className="border-b border-slate-200 px-2 py-2 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-slate-200 px-3 py-2 text-right">
                  {fmtTotal(calc.totalSales)}
                </td>
                <td className="border-b border-slate-200 px-2 py-2 text-right">100.0%</td>
              </tr>
              <tr>
                <td className="sticky left-0 z-10 border-b border-r-2 border-slate-200 bg-white px-3 py-1.5 font-sans text-slate-700">
                  Direct COGS (Resources, Subco, Material, Others)
                </td>
                {calc.monthlyDirectCogs.map((v, i) => (
                  <td key={i} className="border-b border-slate-100 px-2 py-1.5 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-slate-100 px-3 py-1.5 text-right">
                  {fmtTotal(calc.totalDirectCogs)}
                </td>
                <td className="border-b border-slate-100 px-2 py-1.5 text-right text-slate-600">
                  {pct(calc.totalDirectCogs, calc.totalSales)}
                </td>
              </tr>
              <tr>
                <td className="sticky left-0 z-10 border-b border-r-2 border-slate-200 bg-white px-3 py-1.5 font-sans text-slate-700">
                  Direct Misc (36 Blue QB)
                </td>
                {calc.monthlyDirectMisc.map((v, i) => (
                  <td key={i} className="border-b border-slate-100 px-2 py-1.5 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-slate-100 px-3 py-1.5 text-right">
                  {fmtTotal(calc.totalDirectMisc)}
                </td>
                <td className="border-b border-slate-100 px-2 py-1.5 text-right text-slate-600">
                  {pct(calc.totalDirectMisc, calc.totalSales)}
                </td>
              </tr>
              <tr className="bg-emerald-50/70 font-semibold text-emerald-900">
                <td className="sticky left-0 z-10 border-b border-r-2 border-emerald-200 bg-emerald-50 px-3 py-2 font-sans">
                  TOTAL FORECASTED GROSS PROFIT
                </td>
                {calc.monthlyGp.map((v, i) => (
                  <td key={i} className="border-b border-emerald-200 px-2 py-2 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-emerald-200 px-3 py-2 text-right">
                  {fmtTotal(calc.totalGp)}
                </td>
                <td className="border-b border-emerald-200 px-2 py-2 text-right">
                  {pct(calc.totalGp, calc.totalSales)}
                </td>
              </tr>
              <tr>
                <td className="sticky left-0 z-10 border-b border-r-2 border-slate-200 bg-white px-3 py-2 font-sans font-medium text-slate-800">
                  TOTAL COUNTRY G&amp;A EXPENSES
                </td>
                {calc.monthlyGa.map((v, i) => (
                  <td key={i} className="border-b border-slate-200 px-2 py-2 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-slate-200 px-3 py-2 text-right font-semibold">
                  {fmtTotal(calc.totalGa)}
                </td>
                <td className="border-b border-slate-200 px-2 py-2 text-right text-slate-600">
                  {pct(calc.totalGa, calc.totalSales)}
                </td>
              </tr>
              <tr className="bg-teal-50/70 font-semibold text-teal-900">
                <td className="sticky left-0 z-10 border-b border-r-2 border-teal-200 bg-teal-50 px-3 py-2 font-sans">
                  TOTAL FORECASTED EBITDA
                </td>
                {calc.monthlyEbitda.map((v, i) => (
                  <td
                    key={i}
                    className={`border-b border-teal-200 px-2 py-2 text-right ${
                      v < 0 ? 'text-rose-700' : ''
                    }`}
                  >
                    {fmtCell(v)}
                  </td>
                ))}
                <td
                  className={`border-b border-teal-200 px-3 py-2 text-right ${
                    calc.totalEbitda < 0 ? 'text-rose-700' : ''
                  }`}
                >
                  {fmtTotal(calc.totalEbitda)}
                </td>
                <td className="border-b border-teal-200 px-2 py-2 text-right">
                  {pct(calc.totalEbitda, calc.totalSales)}
                </td>
              </tr>
              {(
                [
                  {
                    key: 'depreciationExpensesLocal',
                    label: 'Depreciation Expenses',
                    vals: calc.depreciationExpenses,
                    fy: calc.totalDepreciation,
                    allowNegative: false,
                  },
                  {
                    key: 'exchangeGainLossLocal',
                    label: '77000 Exchange Gain or Loss',
                    vals: calc.exchangeGainLoss,
                    fy: calc.totalExchange,
                    allowNegative: true,
                  },
                  {
                    key: 'interestExpenseLocal',
                    label: 'Interest Expense',
                    vals: calc.interestExpense,
                    fy: calc.totalInterest,
                    allowNegative: false,
                  },
                ] as const
              ).map((item) => (
                <tr key={item.key} className="bg-amber-50/30">
                  <td className="sticky left-0 z-10 border-b border-r-2 border-slate-200 bg-amber-50/90 px-3 py-1.5 font-sans text-slate-700">
                    {item.label}
                  </td>
                  {item.vals.map((v, i) => (
                    <td key={i} className="border-b border-slate-100 px-1.5 py-1 text-right">
                      {canEdit && onChangeOtherExpensesBreakdown && !inUsd ? (
                        <FormattedNumberInput
                          aria-label={`${item.label} ${MONTHS[i]}`}
                          min={item.allowNegative ? undefined : 0}
                          allowNegative={item.allowNegative}
                          maxDecimals={2}
                          value={v}
                          onChange={(nextVal) => {
                            const nextBreakdown: OtherExpensesBreakdownDto = {
                              depreciationExpensesLocal: [...calc.depreciationExpenses],
                              exchangeGainLossLocal: [...calc.exchangeGainLoss],
                              interestExpenseLocal: [...calc.interestExpense],
                            };
                            nextBreakdown[item.key][i] = nextVal;
                            onChangeOtherExpensesBreakdown(nextBreakdown);
                          }}
                          className="w-24 rounded border border-amber-300 bg-white px-1.5 py-0.5 text-right font-mono text-xs text-slate-900 focus:border-indigo-500 focus:outline-none"
                        />
                      ) : (
                        <span>{fmtCell(v)}</span>
                      )}
                    </td>
                  ))}
                  <td className="border-b border-slate-100 px-3 py-1.5 text-right font-semibold">
                    {fmtTotal(item.fy)}
                  </td>
                  <td className="border-b border-slate-100 px-2 py-1.5 text-right text-slate-600">
                    {pct(item.fy, calc.totalSales)}
                  </td>
                </tr>
              ))}
              <tr className="bg-amber-50/70 font-semibold text-amber-950">
                <td className="sticky left-0 z-10 border-b border-r-2 border-amber-200 bg-amber-50 px-3 py-2 font-sans">
                  TOTAL FORECASTED OTHER EXPENSES
                </td>
                {calc.monthlyOtherExpenses.map((v, i) => (
                  <td key={i} className="border-b border-amber-200 px-2 py-2 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-b border-amber-200 px-3 py-2 text-right">
                  {fmtTotal(calc.totalOtherExpenses)}
                </td>
                <td className="border-b border-amber-200 px-2 py-2 text-right">
                  {pct(calc.totalOtherExpenses, calc.totalSales)}
                </td>
              </tr>
              <tr className="bg-indigo-50 font-semibold text-indigo-900">
                <td className="sticky left-0 z-10 border-r-2 border-indigo-200 bg-indigo-50 px-3 py-2.5 font-sans">
                  TOTAL FORECASTED NET PROFIT
                </td>
                {calc.monthlyNetProfit.map((v, i) => (
                  <td
                    key={i}
                    className={`px-2 py-2.5 text-right ${v < 0 ? 'text-rose-700' : ''}`}
                  >
                    {fmtCell(v)}
                  </td>
                ))}
                <td
                  className={`px-3 py-2.5 text-right ${
                    calc.totalNetProfit < 0 ? 'text-rose-700' : ''
                  }`}
                >
                  {fmtTotal(calc.totalNetProfit)}
                </td>
                <td className="px-2 py-2.5 text-right">
                  {pct(calc.totalNetProfit, calc.totalSales)}
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      {renderProjectSection(
        '1. Forecasted Sales by Project',
        'TOTAL FORECASTED SALES',
        (r) => r.sales,
        (r) => r.fySales,
        calc.monthlySales,
        calc.totalSales,
        'bg-slate-100 text-slate-900',
        {
          label: 'Other Revenue',
          vals: calc.otherSales,
          fy: calc.fyOtherSales,
          editKind: 'salesLocal',
        },
      )}

      {renderProjectSection(
        '2. Forecasted Direct COGS & Misc by Project',
        'TOTAL FORECASTED COGS & MISC',
        (r) => r.cogsAndMisc,
        (r) => r.fyCogsAndMisc,
        calc.monthlyTotalCogsAndMisc,
        calc.totalCogsAndMisc,
        'bg-slate-100 text-slate-900',
        {
          label: 'Other Revenue (COGS)',
          vals: calc.otherCogs,
          fy: calc.fyOtherCogs,
          editKind: 'cogsLocal',
        },
        {
          label: 'COGS & Misc % of Sales',
          monthlyNumerators: calc.monthlyTotalCogsAndMisc,
          fyNumerator: calc.totalCogsAndMisc,
        },
      )}

      {renderProjectSection(
        '3. Forecasted Gross Profit by Project',
        'TOTAL FORECASTED GROSS PROFIT',
        (r) => r.gp,
        (r) => r.fyGp,
        calc.monthlyGp,
        calc.totalGp,
        'bg-emerald-50 text-emerald-900',
        {
          label: 'Other Revenue (Gross Profit)',
          vals: calc.otherGp,
          fy: calc.fyOtherGp,
        },
        {
          label: 'Gross Margin %',
          monthlyNumerators: calc.monthlyGp,
          fyNumerator: calc.totalGp,
        },
      )}
    </div>
  );
}
