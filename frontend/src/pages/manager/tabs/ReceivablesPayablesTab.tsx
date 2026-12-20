import { Lock } from 'lucide-react';
import { useMemo, useState } from 'react';
import { MONTHS, formatMoney, type ForecastWorkspaceDto } from '../../../types/forecast';

type SubView = 'R' | 'P';

const QB_ACCOUNT_LABELS: Record<string, string> = {
  '20011': 'Hotels',
  '20012': 'Flat rent',
  '2003': 'Allowances',
  '2004': 'Bank charges',
  '2005': 'Bonus',
  '2006': 'Car Rent Expenses',
  '2007': 'Commissions',
  '20081': 'Mobile charge',
  '20082': 'Fixed telephone',
  '20083': 'Internet and server expenses',
  '20091': 'Consultancy Local',
  '20092': 'Consultancy Expat',
  '2010': 'Courses and training expenses',
  '2011': 'Customs clearance expenses',
  '2012': 'Daily Labor Expense',
  '2013': 'Declaration expenses',
  '20151': 'Financial documentation Expenses',
  '2016': 'Flight Ticket & Visa Expenses',
  '2017': 'Fuel Expenses',
  '20201': 'Computer maintenance',
  '20202': 'Software',
  '2021': 'Kitchen supplies expenses',
  '2022': 'Legalities Expenses',
  '20231': 'Car maintenance & repair',
  '20232': 'Equipment maintenance expenses',
  '20233': 'Furniture maintenance & repair',
  '2024': 'Material expenses',
  '2025': 'Medical Expenses',
  '2026': 'Overtime Expenses',
  '2027': 'Parking Expenses',
  '2028': 'Posting & Stamps Expenses',
  '20292': 'Warehouse rent expenses',
  '20293': 'Equipment rent expenses',
  '2030': 'Salaries Expenses',
  '2031': 'Salaries Tax expenses',
  '20321': 'Company share expenses (Soc Ins)',
  '20322': 'Employee share expenses (Soc Ins)',
  '20323': 'Colleague Box',
  '2033': 'Stationary Expenses',
  '2034': 'Subcontracting expenses',
  '2036': 'Tips expenses',
  '20371': 'Site Delivery expenses',
  '20373': 'Transit Traffic expenses',
  '20374': 'Other transportation',
  '2038': 'Electricity consumption & water',
  '2039': 'Cleaning expenses',
  '2040': 'Depreciation Expenses',
  '2041': 'Other Direct Expenses',
  '2043': 'CSI Expenses',
  '2044': 'Penalties',
  '30152': 'Financial audit expenses',
  '30192': 'Medical insurance Expenses',
  '30291': 'Office rent expenses',
  '3035': 'Taxes expenses',
  '4501': 'Loan 1 (Accrued)',
};

const PAYABLES_LAG_MONTHS: Record<string, number> = {
  '2006': 1,
  '20092': 1,
  '2030': 1,
  '2031': 1,
  '20321': 1,
  '20322': 1,
  '2034': 1,
  '20371': 1,
};

// Exact row order of Excel Sheet P (R132..R189)
const EXCEL_P_QB_ORDER = [
  '20011', '20012', '2003', '2004', '2005', '2006', '2007',
  '20081', '20082', '20083', '20091', '20092', '2010', '2011',
  '2012', '2013', '2016', '2017', '2018', '20201', '20202',
  '2021', '2022', '20231', '20232', '20233', '2024', '2025',
  '2026', '2027', '2028', '20292', '20293', '2030', '2031',
  '20321', '20322', '20323', '2033', '2034', '3035', '2036',
  '20371', '20372', '20373', '20374', '2038', '2039', '2040',
  '2041', '2043', '2044', '20151', '30152', '30192', '30194',
  '30291', '30294', '30324', '4501',
] as const;

const EXCEL_P_QB_RANK = new Map<string, number>(
  EXCEL_P_QB_ORDER.map((qb, idx) => [qb, idx]),
);

function sumArr(arr: number[]): number {
  return arr.reduce((a, b) => a + b, 0);
}

function zeros12(): number[] {
  return new Array<number>(12).fill(0);
}

export function ReceivablesPayablesTab({ workspace }: { workspace: ForecastWorkspaceDto }) {
  const [subView, setSubView] = useState<SubView>('R');
  const [inUsd, setInUsd] = useState(false);

  const fxDivisor = inUsd && workspace.taxFx.fxRateToUsd > 0 ? workspace.taxFx.fxRateToUsd : 1;
  const currency = inUsd ? 'USD' : workspace.currencyCode;
  const decimals = inUsd ? 0 : workspace.currencyDecimals;

  const fmtCell = (v: number) => Math.round(v / fxDivisor).toLocaleString('en-US');
  const fmtTotal = (v: number) => formatMoney(v / fxDivisor, currency, decimals);

  // R (Receivables) calculations per project
  const receivables = useMemo(() => {
    const sumMonthly = (getter: (r: (typeof rows)[number]) => number[]) =>
      MONTHS.map((_, i) => rows.reduce((acc, r) => acc + (getter(r)[i] ?? 0), 0));

    const rows = workspace.projects.map((p) => {
      const m = workspace.projectMetricsByProjectId[p.id];
      const inv = workspace.projectInvoicingByProjectId[p.id];

      const openAccrued = p.openingAccruedRevenueLocal ?? 0;
      const openAr = p.openingAccountsReceivableLocal ?? 0;
      const vatRate = p.vatRateOverride ?? workspace.taxFx.vatRate;
      const whtRate = p.whtRateOverride ?? workspace.taxFx.whtRate;

      const accruedInv = inv?.accruedInvoicingLocal ?? zeros12();
      const sales = m?.salesLocal ?? zeros12();
      const salesInv = inv?.salesInvoicingLocal ?? zeros12();
      const totalInvBeforeVat = inv?.totalInvoicingBeforeVatLocal ?? zeros12();
      const arInclVat = inv?.arInclVatLocal ?? zeros12();
      const whtPayable = inv?.whtPayableLocal ?? zeros12();
      const cashInflow = inv?.cashInflowLocal ?? zeros12();

      const accruedBalance: number[] = [];
      let accBal = openAccrued;
      for (let i = 0; i < 12; i++) {
        accBal = accBal + (sales[i] ?? 0) - (totalInvBeforeVat[i] ?? 0);
        accruedBalance.push(accBal);
      }

      const arBalance: number[] = [];
      let curArBal = openAr;
      for (let i = 0; i < 12; i++) {
        curArBal = curArBal + (arInclVat[i] ?? 0) - (whtPayable[i] ?? 0) - (cashInflow[i] ?? 0);
        arBalance.push(curArBal);
      }

      return {
        project: p,
        openAccrued,
        openAr,
        vatRate,
        whtRate,
        accruedInv,
        sales,
        salesInv,
        totalInvBeforeVat,
        arInclVat,
        cashInflow,
        accruedBalance,
        arBalance,
      };
    });

    const totalOpenAccrued = rows.reduce((a, r) => a + r.openAccrued, 0);
    const totalOpenAr = rows.reduce((a, r) => a + r.openAr, 0);
    const totAccruedInv = sumMonthly((r) => r.accruedInv);
    const totSales = sumMonthly((r) => r.sales);
    const totSalesInv = sumMonthly((r) => r.salesInv);
    const totInvBeforeVat = sumMonthly((r) => r.totalInvBeforeVat);
    const totArInclVat = sumMonthly((r) => r.arInclVat);
    const totCashInflow = sumMonthly((r) => r.cashInflow);
    const totAccruedBal = sumMonthly((r) => r.accruedBalance);
    const totArBal = sumMonthly((r) => r.arBalance);

    return {
      rows,
      totalOpenAccrued,
      totalOpenAr,
      totAccruedInv,
      totSales,
      totSalesInv,
      totInvBeforeVat,
      totArInclVat,
      totCashInflow,
      totAccruedBal,
      totArBal,
    };
  }, [workspace]);

  // P (Payables) calculations aggregated by QB Account
  const payables = useMemo(() => {
    const costByQb = new Map<string, { label: string; monthly: number[] }>();

    const addCost = (qbRaw: string, mIdx: number, amount: number, fallbackLabel?: string) => {
      if (amount === 0) return;
      const qb = qbRaw.trim() || '2041';
      let entry = costByQb.get(qb);
      if (!entry) {
        entry = {
          label: QB_ACCOUNT_LABELS[qb] ?? fallbackLabel ?? `Account ${qb}`,
          monthly: zeros12(),
        };
        costByQb.set(qb, entry);
      }
      entry.monthly[mIdx] += amount;
    };

    // 1. Project QB 51 breakdown
    for (const p of workspace.projects) {
      const m = workspace.projectMetricsByProjectId[p.id];
      if (!m?.qb51Breakdown) continue;
      for (const [qb, arr] of Object.entries(m.qb51Breakdown)) {
        for (let i = 0; i < 12; i++) {
          addCost(qb, i, arr[i] ?? 0);
        }
      }
    }

    // 2. Country G&A lines
    for (const ga of workspace.gaLines) {
      const isExp = ga.category.trim().toLowerCase().replace(/\s+/g, ' ') === 'consultancy expat';
      for (let i = 0; i < 12; i++) {
        const amt = isExp
          ? 0.03 * ((receivables.totSales[i] ?? 0) + (workspace.otherRevenue?.salesLocal[i] ?? 0))
          : (ga.monthlyAmountLocal[i] ?? 0);
        addCost(ga.qbAccountCode, i, amt, ga.category);
      }
    }

    // 3. GA-allocated staff
    for (const r of workspace.resourceLines) {
      if (r.allocationType !== 'GA') continue;
      const start = Math.max(0, Math.min(11, r.startMonth));
      const end = Math.max(start, Math.min(11, r.endMonth));
      for (let i = 0; i < 12; i++) {
        if (i >= start && i <= end) {
          addCost('2030', i, r.netSalaryLocal);
          addCost('2031', i, r.salaryTaxLocal);
          addCost('20321', i, r.socInsCoLocal);
          addCost('20322', i, r.socInsEmpLocal);
        }
        if (r.trainingMonth === i) addCost('2010', i, r.trainingAmountLocal);
        if (r.coursesMonth === i) addCost('2010', i, r.coursesAmountLocal);
      }
    }

    // 4. Other Revenue (COGS) -> Financial documentation Expenses (20151)
    if (workspace.otherRevenue?.cogsLocal) {
      for (let i = 0; i < 12; i++) {
        addCost('20151', i, workspace.otherRevenue.cogsLocal[i] ?? 0);
      }
    }

    const openingLines = workspace.openingLiabilityLines ?? [];
    const apLines = openingLines.filter((x) => x.liabilityType === 'AP');
    const accruedLines = openingLines.filter((x) => x.liabilityType === 'ACCRUED');

    const openByQb = new Map<string, { openBal: number; monthlyOut: number[] }>();
    for (const ol of openingLines) {
      const qb = ol.qbAccountCode.trim() || '2041';
      if (!costByQb.has(qb)) {
        costByQb.set(qb, {
          label: QB_ACCOUNT_LABELS[qb] ?? ol.description ?? `Account ${qb}`,
          monthly: zeros12(),
        });
      }
      let op = openByQb.get(qb);
      if (!op) {
        op = { openBal: 0, monthlyOut: zeros12() };
        openByQb.set(qb, op);
      }
      op.openBal += ol.openingBalanceLocal;
      for (let i = 0; i < 12; i++) {
        op.monthlyOut[i] += ol.monthlyOutflowLocal[i] ?? 0;
      }
    }

    const rows = Array.from(costByQb.entries())
      .map(([qb, { label, monthly }]) => {
        const lagMonths = PAYABLES_LAG_MONTHS[qb] ?? 0;
        const opExOutflow = MONTHS.map((_, i) =>
          lagMonths === 0 ? monthly[i] : i >= lagMonths ? monthly[i - lagMonths] : 0,
        );
        const opInfo = openByQb.get(qb);
        const openingBalance = opInfo?.openBal ?? 0;
        const openingOutflow = opInfo?.monthlyOut ?? zeros12();
        const totalOutflow = MONTHS.map((_, i) => opExOutflow[i] + openingOutflow[i]);

        const balance: number[] = [];
        let bal = openingBalance;
        for (let i = 0; i < 12; i++) {
          bal = bal + monthly[i] - totalOutflow[i];
          balance.push(bal);
        }
        return {
          qb,
          label,
          lagMonths,
          openingBalance,
          cost: monthly,
          opExOutflow,
          totalOutflow,
          balance,
          fyCost: sumArr(monthly),
          fyOpExOutflow: sumArr(opExOutflow),
          fyTotalOutflow: sumArr(totalOutflow),
          decBalance: balance[11] ?? 0,
        };
      })
      .filter(
        (r) =>
          Math.abs(r.fyCost) > 0.01 ||
          Math.abs(r.openingBalance) > 0.01 ||
          Math.abs(r.fyTotalOutflow) > 0.01,
      )
      .sort((a, b) => {
        const ra = EXCEL_P_QB_RANK.get(a.qb) ?? Number.MAX_SAFE_INTEGER;
        const rb = EXCEL_P_QB_RANK.get(b.qb) ?? Number.MAX_SAFE_INTEGER;
        if (ra !== rb) return ra - rb;
        return a.qb.localeCompare(b.qb, undefined, { numeric: true });
      });

    const totalOpenAp = apLines.reduce((a, x) => a + x.openingBalanceLocal, 0);
    const totalOpenAccrued = accruedLines.reduce((a, x) => a + x.openingBalanceLocal, 0);
    const totalOpenLiabilities = totalOpenAp + totalOpenAccrued;

    const totApOutflow = MONTHS.map((_, i) =>
      apLines.reduce((a, x) => a + (x.monthlyOutflowLocal[i] ?? 0), 0),
    );
    const totAccruedOutflow = MONTHS.map((_, i) =>
      accruedLines.reduce((a, x) => a + (x.monthlyOutflowLocal[i] ?? 0), 0),
    );
    const totCost = MONTHS.map((_, i) => rows.reduce((a, r) => a + r.cost[i], 0));
    const totOpExOutflow = MONTHS.map((_, i) => rows.reduce((a, r) => a + r.opExOutflow[i], 0));
    const totTotalOutflow = MONTHS.map((_, i) => rows.reduce((a, r) => a + r.totalOutflow[i], 0));
    const totBalance = MONTHS.map((_, i) => rows.reduce((a, r) => a + r.balance[i], 0));

    return {
      apLines,
      accruedLines,
      totalOpenAp,
      totalOpenAccrued,
      totalOpenLiabilities,
      totApOutflow,
      totAccruedOutflow,
      rows,
      totCost,
      totOpExOutflow,
      totTotalOutflow,
      totBalance,
      fyTotalCost: sumArr(totCost),
      fyOpExOutflow: sumArr(totOpExOutflow),
      fyTotalOutflow: sumArr(totTotalOutflow),
      decTotalBalance: totBalance[11] ?? 0,
    };
  }, [workspace, receivables.totSales]);

  const renderRTable = (
    title: string,
    totalLabel: string,
    extraColHeader: string | null,
    getExtraCell: ((r: (typeof receivables.rows)[number]) => string) | null,
    extraFooter: string | null,
    getMonthly: (r: (typeof receivables.rows)[number]) => number[],
    totalMonthly: number[],
    isBalanceTable = false,
    accentClass = 'bg-slate-100 text-slate-900',
  ) => (
    <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <h3 className="text-base font-semibold text-slate-900">{title}</h3>
      <div className="max-h-[48vh] overflow-auto rounded-lg border border-slate-200">
        <table className="w-full border-separate border-spacing-0 text-left text-xs">
          <thead className="sticky top-0 z-30 bg-slate-50 text-slate-600">
            <tr>
              <th className="sticky left-0 z-40 w-[105px] min-w-[105px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                Customer
              </th>
              <th className="sticky left-[105px] z-40 w-[90px] min-w-[90px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                Project ID
              </th>
              <th className="sticky left-[195px] z-40 w-[180px] min-w-[180px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                Project
              </th>
              {extraColHeader && (
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  {extraColHeader}
                </th>
              )}
              {MONTHS.map((m) => (
                <th key={m} className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  {m}
                </th>
              ))}
              <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                {isBalanceTable ? 'Dec Ending' : 'FY Total'}
              </th>
            </tr>
          </thead>
          <tbody>
            {receivables.rows.map((row) => {
              const vals = getMonthly(row);
              const endVal = isBalanceTable ? (vals[11] ?? 0) : sumArr(vals);
              return (
                <tr key={row.project.id} className="hover:bg-slate-50/60">
                  <td className="sticky left-0 z-20 w-[105px] min-w-[105px] border-b border-slate-100 bg-white px-2 py-1.5 text-slate-600">
                    {row.project.customer}
                  </td>
                  <td className="sticky left-[105px] z-20 w-[90px] min-w-[90px] border-b border-slate-100 bg-white px-2 py-1.5 font-mono font-medium">
                    {row.project.code}
                  </td>
                  <td className="sticky left-[195px] z-20 w-[180px] min-w-[180px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 font-medium text-slate-900">
                    {row.project.name}
                  </td>
                  {getExtraCell && (
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-600">
                      {getExtraCell(row)}
                    </td>
                  )}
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
                      endVal < 0 ? 'text-rose-700' : 'text-slate-900'
                    }`}
                  >
                    {fmtTotal(endVal)}
                  </td>
                </tr>
              );
            })}
          </tbody>
          <tfoot className="sticky bottom-0 z-30 font-mono text-xs">
            <tr className={`font-semibold ${accentClass}`}>
              <td
                colSpan={3}
                className={`sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 px-2 py-2 font-sans ${accentClass}`}
              >
                {totalLabel}
              </td>
              {extraColHeader && (
                <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  {extraFooter ?? '—'}
                </td>
              )}
              {totalMonthly.map((v, i) => (
                <td key={i} className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  {fmtCell(v)}
                </td>
              ))}
              <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                {fmtTotal(isBalanceTable ? (totalMonthly[11] ?? 0) : sumArr(totalMonthly))}
              </td>
            </tr>
          </tfoot>
        </table>
      </div>
    </section>
  );

  const renderOpeningTable = (
    title: string,
    counterpartyHeader: string,
    totalLabel: string,
    lines: typeof payables.apLines,
    totalOpening: number,
    totalMonthly: number[],
  ) => (
    <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <h3 className="text-base font-semibold text-slate-900">{title}</h3>
      {lines.length === 0 ? (
        <p className="text-xs text-slate-500">No opening balance lines recorded.</p>
      ) : (
        <div className="max-h-[42vh] overflow-auto rounded-lg border border-slate-200">
          <table className="w-full border-separate border-spacing-0 text-left text-xs">
            <thead className="sticky top-0 z-30 bg-slate-50 text-slate-600">
              <tr>
                <th className="sticky left-0 z-40 w-[185px] min-w-[185px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                  Description
                </th>
                <th className="sticky left-[185px] z-40 w-[190px] min-w-[190px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                  {counterpartyHeader}
                </th>
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  Opening Bal
                </th>
                {MONTHS.map((m) => (
                  <th key={m} className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                    {m}
                  </th>
                ))}
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  FY Total
                </th>
              </tr>
            </thead>
            <tbody>
              {lines.map((line) => {
                const fySum = sumArr(line.monthlyOutflowLocal);
                return (
                  <tr key={line.id} className="hover:bg-slate-50/60">
                    <td className="sticky left-0 z-20 w-[185px] min-w-[185px] border-b border-slate-100 bg-white px-2 py-1.5 font-medium text-slate-700">
                      {line.description}
                    </td>
                    <td className="sticky left-[185px] z-20 w-[190px] min-w-[190px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 text-slate-900">
                      {line.counterpartyOrAccount}
                    </td>
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-700">
                      {fmtCell(line.openingBalanceLocal)}
                    </td>
                    {MONTHS.map((_, i) => {
                      const v = line.monthlyOutflowLocal[i] ?? 0;
                      return (
                        <td key={i} className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-800">
                          {fmtCell(v)}
                        </td>
                      );
                    })}
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold text-slate-900">
                      {fmtTotal(fySum)}
                    </td>
                  </tr>
                );
              })}
            </tbody>
            <tfoot className="sticky bottom-0 z-30 font-mono text-xs">
              <tr className="bg-slate-100 font-semibold text-slate-900">
                <td
                  colSpan={2}
                  className="sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 bg-slate-100 px-2 py-2 font-sans"
                >
                  {totalLabel}
                </td>
                <td className="border-t-2 border-slate-200 bg-slate-100 px-2 py-2 text-right">
                  {fmtTotal(totalOpening)}
                </td>
                {totalMonthly.map((v, i) => (
                  <td key={i} className="border-t-2 border-slate-200 bg-slate-100 px-2 py-2 text-right">
                    {fmtCell(v)}
                  </td>
                ))}
                <td className="border-t-2 border-slate-200 bg-slate-100 px-2 py-2 text-right">
                  {fmtTotal(sumArr(totalMonthly))}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      )}
    </section>
  );

  const renderPTable = (
    title: string,
    totalLabel: string,
    showTerms: boolean,
    getMonthly: (r: (typeof payables.rows)[number]) => number[],
    totalMonthly: number[],
    isBalanceTable = false,
    accentClass = 'bg-slate-100 text-slate-900',
    showOpeningCol = false,
  ) => (
    <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <h3 className="text-base font-semibold text-slate-900">{title}</h3>
      <div className="max-h-[48vh] overflow-auto rounded-lg border border-slate-200">
        <table className="w-full border-separate border-spacing-0 text-left text-xs">
          <thead className="sticky top-0 z-30 bg-slate-50 text-slate-600">
            <tr>
              <th className="sticky left-0 z-40 w-[85px] min-w-[85px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                QB Code
              </th>
              <th className="sticky left-[85px] z-40 w-[230px] min-w-[230px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                Account Description
              </th>
              {showTerms && (
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  Terms
                </th>
              )}
              {showOpeningCol && (
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  Opening Bal
                </th>
              )}
              {MONTHS.map((m) => (
                <th key={m} className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  {m}
                </th>
              ))}
              <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                {isBalanceTable ? 'Dec Ending' : 'FY Total'}
              </th>
            </tr>
          </thead>
          <tbody>
            {payables.rows.map((row) => {
              const vals = getMonthly(row);
              const endVal = isBalanceTable ? (vals[11] ?? 0) : sumArr(vals);
              return (
                <tr key={row.qb} className="hover:bg-slate-50/60">
                  <td className="sticky left-0 z-20 w-[85px] min-w-[85px] border-b border-slate-100 bg-white px-2 py-1.5 font-mono font-medium text-slate-700">
                    {row.qb}
                  </td>
                  <td className="sticky left-[85px] z-20 w-[230px] min-w-[230px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 font-medium text-slate-900">
                    {row.label}
                  </td>
                  {showTerms && (
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-600">
                      {row.lagMonths}m
                    </td>
                  )}
                  {showOpeningCol && (
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-600">
                      {fmtCell(row.openingBalance)}
                    </td>
                  )}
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
                      endVal < 0 ? 'text-rose-700' : 'text-slate-900'
                    }`}
                  >
                    {fmtTotal(endVal)}
                  </td>
                </tr>
              );
            })}
          </tbody>
          <tfoot className="sticky bottom-0 z-30 font-mono text-xs">
            <tr className={`font-semibold ${accentClass}`}>
              <td
                colSpan={2}
                className={`sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 px-2 py-2 font-sans ${accentClass}`}
              >
                {totalLabel}
              </td>
              {showTerms && (
                <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  —
                </td>
              )}
              {showOpeningCol && (
                <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  {fmtTotal(payables.totalOpenLiabilities)}
                </td>
              )}
              {totalMonthly.map((v, i) => (
                <td key={i} className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                  {fmtCell(v)}
                </td>
              ))}
              <td className={`border-t-2 border-slate-200 px-2 py-2 text-right ${accentClass}`}>
                {fmtTotal(isBalanceTable ? (totalMonthly[11] ?? 0) : sumArr(totalMonthly))}
              </td>
            </tr>
          </tfoot>
        </table>
      </div>
    </section>
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
        <div>
          <h2 className="flex flex-wrap items-center gap-2 text-lg font-semibold text-slate-900">
            <span>
              Receivables (R) &amp; Payables (P) — {workspace.countryName} ({workspace.fiscalYear})
            </span>
            <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-700">
              <Lock className="h-3 w-3" aria-hidden="true" />
              Read-Only • Auto-Calculated
            </span>
          </h2>
          <p className="mt-0.5 text-xs text-slate-500">
            Auto-calculated Accrued Revenue, AR, Cash Collections (Sheet R) and Operating Expense
            Payables &amp; Cash Outflow (Sheet P).
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <div role="group" aria-label="R and P sub-view" className="flex rounded-lg border border-slate-300 bg-slate-50 p-0.5 text-xs">
            <button
              type="button"
              onClick={() => setSubView('R')}
              className={`rounded-md px-3 py-1.5 font-medium transition ${
                subView === 'R' ? 'bg-indigo-600 text-white shadow-sm' : 'text-slate-700 hover:bg-white'
              }`}
            >
              R — Receivables
            </button>
            <button
              type="button"
              onClick={() => setSubView('P')}
              className={`rounded-md px-3 py-1.5 font-medium transition ${
                subView === 'P' ? 'bg-indigo-600 text-white shadow-sm' : 'text-slate-700 hover:bg-white'
              }`}
            >
              P — Payables
            </button>
          </div>

          <button
            type="button"
            onClick={() => setInUsd((prev) => !prev)}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
          >
            Currency: {inUsd ? `USD (FX ${workspace.taxFx.fxRateToUsd})` : workspace.currencyCode}
          </button>
        </div>
      </div>

      {subView === 'R' ? (
        <>
          <section className="grid gap-3 sm:grid-cols-2 lg:grid-cols-6">
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">Opening Accrued</p>
              <p className="mt-1 text-base font-semibold text-slate-900">
                {fmtTotal(receivables.totalOpenAccrued)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">Opening AR</p>
              <p className="mt-1 text-base font-semibold text-slate-900">
                {fmtTotal(receivables.totalOpenAr)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">FY Invoicing (Incl. VAT)</p>
              <p className="mt-1 text-base font-semibold text-slate-900">
                {fmtTotal(sumArr(receivables.totArInclVat))}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">FY Cash Inflow</p>
              <p className="mt-1 text-base font-semibold text-emerald-700">
                {fmtTotal(sumArr(receivables.totCashInflow))}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">Dec Ending Accrued</p>
              <p className="mt-1 text-base font-semibold text-indigo-700">
                {fmtTotal(receivables.totAccruedBal[11] ?? 0)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-3.5 shadow-sm">
              <p className="text-xs text-slate-500">Dec Ending AR</p>
              <p className="mt-1 text-base font-semibold text-indigo-700">
                {fmtTotal(receivables.totArBal[11] ?? 0)}
              </p>
            </div>
          </section>

          {renderRTable(
            'R1. Opening Accrued Revenues Forecasted Invoicing',
            'TOTAL OPENING ACCRUED INVOICING',
            'Opening Bal',
            (r) => fmtCell(r.openAccrued),
            fmtTotal(receivables.totalOpenAccrued),
            (r) => r.accruedInv,
            receivables.totAccruedInv,
          )}

          {renderRTable(
            'R2. Forecasted Sales (Before VAT)',
            'TOTAL FORECASTED SALES',
            null,
            null,
            null,
            (r) => r.sales,
            receivables.totSales,
          )}

          {renderRTable(
            'R3. Sales Forecasted Invoicing (Before VAT)',
            'TOTAL SALES INVOICING',
            'VAT %',
            (r) => `${(r.vatRate * 100).toFixed(1)}%`,
            null,
            (r) => r.salesInv,
            receivables.totSalesInv,
          )}

          {renderRTable(
            'R4. Total Forecasted Invoicing (Before VAT)',
            'TOTAL INVOICING BEFORE VAT',
            null,
            null,
            null,
            (r) => r.totalInvBeforeVat,
            receivables.totInvBeforeVat,
          )}

          {renderRTable(
            'R5. Total Forecasted Invoicing With VAT (AR Additions)',
            'TOTAL INVOICING WITH VAT',
            'Opening AR',
            (r) => fmtCell(r.openAr),
            fmtTotal(receivables.totalOpenAr),
            (r) => r.arInclVat,
            receivables.totArInclVat,
          )}

          {renderRTable(
            'R6. Forecasted Operation Cash Inflow (Net Collections)',
            'TOTAL OPERATION CASH INFLOW',
            'WHT %',
            (r) => `${(r.whtRate * 100).toFixed(1)}%`,
            null,
            (r) => r.cashInflow,
            receivables.totCashInflow,
            false,
            'bg-emerald-50 text-emerald-900',
          )}

          {renderRTable(
            'R7. Forecasted Accrued Revenues Ending Balance',
            'TOTAL ACCRUED REVENUES BALANCE',
            'Opening Bal',
            (r) => fmtCell(r.openAccrued),
            fmtTotal(receivables.totalOpenAccrued),
            (r) => r.accruedBalance,
            receivables.totAccruedBal,
            true,
            'bg-indigo-50 text-indigo-900',
          )}

          {renderRTable(
            'R8. Forecasted Accounts Receivable Ending Balance',
            'TOTAL ACCOUNTS RECEIVABLE BALANCE',
            'Opening AR',
            (r) => fmtCell(r.openAr),
            fmtTotal(receivables.totalOpenAr),
            (r) => r.arBalance,
            receivables.totArBal,
            true,
            'bg-indigo-50 text-indigo-900',
          )}
        </>
      ) : (
        <>
          <section className="grid gap-4 sm:grid-cols-3">
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs text-slate-500">Opening Liabilities (P1 + P2)</p>
              <p className="mt-1 text-lg font-semibold text-slate-900">
                {fmtTotal(payables.totalOpenLiabilities)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs text-slate-500">FY Total Cash Outflow (P5)</p>
              <p className="mt-1 text-lg font-semibold text-amber-700">
                {fmtTotal(payables.fyTotalOutflow)}
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs text-slate-500">Dec Ending Liabilities Balance (P6)</p>
              <p className="mt-1 text-lg font-semibold text-indigo-700">
                {fmtTotal(payables.decTotalBalance)}
              </p>
            </div>
          </section>

          {renderOpeningTable(
            'P1. Accounts Payable Forecasted Cash Outflow (Opening AP Balance)',
            'Supplier',
            'TOTAL ACCOUNTS PAYABLE CASH OUTFLOW',
            payables.apLines,
            payables.totalOpenAp,
            payables.totApOutflow,
          )}

          {renderOpeningTable(
            'P2. Accrued Expenses Forecasted Cash Outflow (Opening Accrued Balance)',
            'Accrued Account',
            'TOTAL ACCRUED EXPENSES CASH OUTFLOW',
            payables.accruedLines,
            payables.totalOpenAccrued,
            payables.totAccruedOutflow,
          )}

          {renderPTable(
            'P3. Operation Expenses Forecasted Cost (by QB Account)',
            'TOTAL OPERATION EXPENSES COST',
            false,
            (r) => r.cost,
            payables.totCost,
          )}

          {renderPTable(
            'P4. Operation Expenses Forecasted Cash Outflow (with Payment Terms Lag)',
            'TOTAL OPERATION EXPENSES CASH OUTFLOW',
            true,
            (r) => r.opExOutflow,
            payables.totOpExOutflow,
            false,
            'bg-amber-50 text-amber-900',
          )}

          {renderPTable(
            'P5. Total Forecasted Cash Outflow (P1 + P2 + P4)',
            'TOTAL FORECASTED CASH OUTFLOW',
            false,
            (r) => r.totalOutflow,
            payables.totTotalOutflow,
            false,
            'bg-rose-50 text-rose-900',
          )}

          {renderPTable(
            'P6. Forecasted Liabilities Ending Balance',
            'TOTAL LIABILITIES ENDING BALANCE',
            false,
            (r) => r.balance,
            payables.totBalance,
            true,
            'bg-indigo-50 text-indigo-900',
            true,
          )}
        </>
      )}
    </div>
  );
}
