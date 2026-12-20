import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { useState } from 'react';
import { FormattedNumberInput } from '../../../components/common/FormattedNumberInput';
import { DataEntryToolbar } from '../../../components/ingestion/DataEntryToolbar';
import { ApiError, apiRequest } from '../../../lib/apiClient';
import {
  MONTHS,
  formatMoney,
  type CashFlowInputDto,
  type DurationUnit,
  type ForecastProjectLineDto,
  type ForecastWorkspaceDto,
  type GaLineDto,
  type ProjectSummaryDto,
} from '../../../types/forecast';

export function ProjectsListTab({
  workspace,
  canEdit,
  onOpenAddProject,
  onReload,
}: {
  workspace: ForecastWorkspaceDto;
  canEdit: boolean;
  onOpenAddProject: () => void;
  onReload: () => void;
}) {
  const totalAccrued = workspace.projects.reduce((s, p) => s + p.openingAccruedRevenueLocal, 0);
  const totalAr = workspace.projects.reduce((s, p) => s + p.openingAccountsReceivableLocal, 0);

  return (
    <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-semibold text-slate-900">
            Projects Master List ({workspace.projects.length})
          </h3>
          <p className="text-xs text-slate-500">
            Read-only Excel-matched master view with Opening Accrued &amp; AR balances.
          </p>
        </div>
        <DataEntryToolbar
          datasetName="PROJECTS"
          countryCode={workspace.countryCode}
          fiscalYear={workspace.fiscalYear}
          canEdit={canEdit}
          addLabel="Add Project"
          onAddClick={onOpenAddProject}
          onImported={onReload}
        />
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-left text-xs">
          <thead className="bg-slate-50 uppercase text-slate-500">
            <tr>
              <th className="px-3 py-2.5">Country</th>
              <th className="px-3 py-2.5">Customer</th>
              <th className="px-3 py-2.5">Project ID</th>
              <th className="px-3 py-2.5">Project</th>
              <th className="px-3 py-2.5">QB Cost Center</th>
              <th className="px-3 py-2.5 text-right">Accrued Revenues Balance</th>
              <th className="px-3 py-2.5 text-right">Accounts Receivable Balance</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {workspace.projects.map((p) => (
              <tr key={p.id} className="hover:bg-slate-50">
                <td className="px-3 py-2 font-medium">{workspace.countryCode}</td>
                <td className="px-3 py-2">{p.customer}</td>
                <td className="px-3 py-2 font-mono">{p.code}</td>
                <td className="px-3 py-2 font-medium text-slate-900">{p.name}</td>
                <td className="px-3 py-2 text-slate-600">{p.qbCostCenter}</td>
                <td className="px-3 py-2 text-right font-mono">
                  {formatMoney(p.openingAccruedRevenueLocal, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
                <td className="px-3 py-2 text-right font-mono">
                  {formatMoney(p.openingAccountsReceivableLocal, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
              </tr>
            ))}
          </tbody>
          <tfoot className="bg-slate-100 font-semibold text-slate-900">
            <tr>
              <td colSpan={5} className="px-3 py-2.5">
                TOTAL
              </td>
              <td className="px-3 py-2.5 text-right font-mono">
                {formatMoney(totalAccrued, workspace.currencyCode, workspace.currencyDecimals)}
              </td>
              <td className="px-3 py-2.5 text-right font-mono">
                {formatMoney(totalAr, workspace.currencyCode, workspace.currencyDecimals)}
              </td>
            </tr>
          </tfoot>
        </table>
      </div>
    </section>
  );
}

export function SalesSiteTypesTab({
  workspace,
  selectedLine,
  canEdit,
  onUpdateLine,
  onOpenAddSiteType,
  onReload,
}: {
  workspace: ForecastWorkspaceDto;
  selectedLine: ForecastProjectLineDto | undefined;
  canEdit: boolean;
  onUpdateLine: (next: ForecastProjectLineDto) => void;
  onOpenAddSiteType: () => void;
  onReload: () => void;
}) {
  if (!selectedLine) return null;

  const monthlySalesBeforeVat = MONTHS.map((_, mIdx) => {
    if (selectedLine.salesInputMode === 'AVG_PRICE') {
      return selectedLine.avgPriceLocal * (selectedLine.monthlyActivityCountOverride[mIdx] ?? 0);
    }
    return selectedLine.siteTypes.reduce(
      (sum, st) => sum + st.unitPriceLocal * (st.monthlyQty[mIdx] ?? 0),
      0,
    );
  });
  const projForSales = workspace.projects.find((p) => p.id === selectedLine.projectId);
  const effectiveSalesVat = projForSales?.vatRateOverride ?? workspace.taxFx.vatRate;
  const monthlySalesInclVat = monthlySalesBeforeVat.map(
    (v) => v * (1 + effectiveSalesVat),
  );
  const fySalesBeforeVat = monthlySalesBeforeVat.reduce((a, b) => a + b, 0);
  const fySalesInclVat = monthlySalesInclVat.reduce((a, b) => a + b, 0);
  const dec = workspace.currencyDecimals;

  return (
    <section className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <h3 className="text-base font-semibold text-slate-900">Sales &amp; Site Types</h3>
          <select
            aria-label="Sales input mode"
            disabled={!canEdit}
            value={selectedLine.salesInputMode}
            onChange={(e) =>
              onUpdateLine({
                ...selectedLine,
                salesInputMode: e.target.value as 'ACTIVITY_DETAIL' | 'AVG_PRICE',
              })
            }
            className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs"
          >
            <option value="ACTIVITY_DETAIL">Qty × Site Type Price</option>
            <option value="AVG_PRICE">Total Site Types × Avg Price</option>
          </select>
        </div>

        <DataEntryToolbar
          datasetName="SALES_SITE_TYPES"
          countryCode={workspace.countryCode}
          fiscalYear={workspace.fiscalYear}
          canEdit={canEdit}
          addLabel="Add Site Type"
          onAddClick={onOpenAddSiteType}
          onImported={onReload}
        />
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-left text-xs">
          <thead className="bg-slate-50 text-slate-500">
            <tr>
              <th className="px-2 py-2">Code</th>
              <th className="px-2 py-2">Description</th>
              <th className="px-2 py-2 text-right">Unit Price</th>
              {MONTHS.map((m) => (
                <th key={m} className="px-1.5 py-2 text-right">
                  {m}
                </th>
              ))}
              <th className="px-2 py-2 text-right">FY Total</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {selectedLine.siteTypes.map((st, idx) => {
              const rowSales = st.monthlyQty.reduce(
                (sum, q) => sum + st.unitPriceLocal * q,
                0,
              );
              return (
                <tr key={st.id}>
                  <td className="px-2 py-1.5 font-mono font-semibold">{st.typeCode}</td>
                  <td className="px-2 py-1.5">{st.description}</td>
                  <td className="px-2 py-1.5 text-right">
                    <FormattedNumberInput
                      min={0}
                      maxDecimals={4}
                      disabled={!canEdit}
                      value={st.unitPriceLocal}
                      onChange={(val) => {
                        const next = [...selectedLine.siteTypes];
                        next[idx] = { ...st, unitPriceLocal: val };
                        onUpdateLine({ ...selectedLine, siteTypes: next });
                      }}
                      className="w-28 rounded border border-slate-300 px-1.5 py-1 text-right font-mono"
                    />
                  </td>
                  {MONTHS.map((_, mIdx) => (
                    <td key={mIdx} className="px-1 py-1.5 text-right">
                      <FormattedNumberInput
                        min={0}
                        maxDecimals={6}
                        disabled={!canEdit}
                        value={st.monthlyQty[mIdx] ?? 0}
                        onChange={(val) => {
                          const nextQty = [...st.monthlyQty];
                          nextQty[mIdx] = val;
                          const next = [...selectedLine.siteTypes];
                          next[idx] = { ...st, monthlyQty: nextQty };
                          onUpdateLine({ ...selectedLine, siteTypes: next });
                        }}
                        className="w-14 rounded border border-slate-300 px-1 py-1 text-right font-mono"
                      />
                    </td>
                  ))}
                  <td className="px-2 py-1.5 text-right font-mono font-medium text-slate-900">
                    {rowSales.toLocaleString('en-US', {
                      minimumFractionDigits: dec,
                      maximumFractionDigits: dec,
                    })}
                  </td>
                </tr>
              );
            })}
          </tbody>
          <tfoot className="border-t-2 border-slate-200 bg-slate-50 font-mono text-xs">
            <tr className="font-semibold text-slate-900">
              <td colSpan={3} className="px-2 py-2">
                Total Sales / Month (Before VAT)
              </td>
              {monthlySalesBeforeVat.map((val, mIdx) => (
                <td key={mIdx} className="px-1.5 py-2 text-right">
                  {val.toLocaleString('en-US', {
                    minimumFractionDigits: dec,
                    maximumFractionDigits: dec,
                  })}
                </td>
              ))}
              <td className="px-2 py-2 text-right">
                {fySalesBeforeVat.toLocaleString('en-US', {
                  minimumFractionDigits: dec,
                  maximumFractionDigits: dec,
                })}
              </td>
            </tr>
            <tr className="font-semibold text-indigo-700">
              <td colSpan={3} className="px-2 py-2">
                Total Sales / Month (Incl. {(effectiveSalesVat * 100).toFixed(2)}% VAT)
              </td>
              {monthlySalesInclVat.map((val, mIdx) => (
                <td key={mIdx} className="px-1.5 py-2 text-right">
                  {val.toLocaleString('en-US', {
                    minimumFractionDigits: dec,
                    maximumFractionDigits: dec,
                  })}
                </td>
              ))}
              <td className="px-2 py-2 text-right">
                {fySalesInclVat.toLocaleString('en-US', {
                  minimumFractionDigits: dec,
                  maximumFractionDigits: dec,
                })}
              </td>
            </tr>
          </tfoot>
        </table>
      </div>

      <div className="grid gap-3 rounded-lg bg-slate-50 p-3 text-xs sm:grid-cols-2">
        <div>
          <span className="text-slate-500">FY Sales (Before VAT): </span>
          <strong className="font-mono text-slate-900">
            {formatMoney(fySalesBeforeVat, workspace.currencyCode, dec)}
          </strong>
        </div>
        <div>
          <span className="text-slate-500">
            FY Sales (Incl. {(effectiveSalesVat * 100).toFixed(2)}% VAT):{' '}
          </span>
          <strong className="font-mono text-indigo-700">
            {formatMoney(fySalesInclVat, workspace.currencyCode, dec)}
          </strong>
        </div>
      </div>
    </section>
  );
}

export function GrossProfitTab({
  workspace,
  selectedProject,
  onSelectProject,
}: {
  workspace: ForecastWorkspaceDto;
  selectedProject: ProjectSummaryDto | undefined;
  onSelectProject: (projectId: string) => void;
}) {
  const pm = selectedProject ? workspace.projectMetricsByProjectId[selectedProject.id] : undefined;
  const annualSales = pm ? pm.salesLocal.reduce((a, b) => a + b, 0) : 0;
  const annualCogs = pm ? pm.totalDirectCogsAndMiscLocal.reduce((a, b) => a + b, 0) : 0;
  const annualGp = annualSales - annualCogs;
  const gmPct = annualSales > 0 ? (annualGp / annualSales) * 100 : 0;
  const monthlyGp = pm
    ? MONTHS.map((_, i) => (pm.salesLocal[i] ?? 0) - (pm.totalDirectCogsAndMiscLocal[i] ?? 0))
    : new Array<number>(12).fill(0);
  const monthlyGmPct = pm
    ? MONTHS.map((_, i) => {
        const s = pm.salesLocal[i] ?? 0;
        return s > 0 ? (monthlyGp[i] / s) * 100 : null;
      })
    : new Array<number | null>(12).fill(null);

  const allProjectsMonthlyGp = new Array<number>(12).fill(0);
  let allProjectsSales = 0;
  let allProjectsGp = 0;
  for (const p of workspace.projects) {
    const m = workspace.projectMetricsByProjectId[p.id];
    if (!m) continue;
    for (let i = 0; i < 12; i++) {
      const gpM = (m.salesLocal[i] ?? 0) - (m.totalDirectCogsAndMiscLocal[i] ?? 0);
      allProjectsMonthlyGp[i] += gpM;
      allProjectsSales += m.salesLocal[i] ?? 0;
      allProjectsGp += gpM;
    }
  }
  const allProjectsGmPct = allProjectsSales > 0 ? (allProjectsGp / allProjectsSales) * 100 : 0;

  return (
    <div className="space-y-6">
      {selectedProject && (
        <section className="grid gap-4 sm:grid-cols-4">
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Annual Sales ({selectedProject.code})</p>
            <p className="mt-1 text-lg font-semibold">
              {formatMoney(annualSales, workspace.currencyCode, workspace.currencyDecimals)}
            </p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Total Direct COGS &amp; Misc</p>
            <p className="mt-1 text-lg font-semibold">
              {formatMoney(annualCogs, workspace.currencyCode, workspace.currencyDecimals)}
            </p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Gross Profit</p>
            <p className="mt-1 text-lg font-semibold text-emerald-700">
              {formatMoney(annualGp, workspace.currencyCode, workspace.currencyDecimals)}
            </p>
          </div>
          <div className="rounded-xl border border-slate-200 bg-white p-4">
            <p className="text-xs text-slate-500">Gross Margin %</p>
            <p className="mt-1 text-lg font-semibold text-indigo-700">{gmPct.toFixed(1)}%</p>
          </div>
        </section>
      )}

      {selectedProject && pm && (
        <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
          <h3 className="mb-3 text-base font-semibold text-slate-900">
            Monthly Gross Profit — {selectedProject.code} ({workspace.currencyCode})
          </h3>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="bg-slate-50 uppercase text-slate-500">
                <tr>
                  <th className="px-3 py-2">Metric</th>
                  {MONTHS.map((m) => (
                    <th key={m} className="px-2 py-2 text-right">
                      {m}
                    </th>
                  ))}
                  <th className="px-3 py-2 text-right">FY Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                <tr>
                  <td className="px-3 py-2 font-medium text-slate-800">Sales (Before VAT)</td>
                  {pm.salesLocal.map((v, i) => (
                    <td key={i} className="px-2 py-2 text-right font-mono">
                      {Math.round(v).toLocaleString('en-US')}
                    </td>
                  ))}
                  <td className="px-3 py-2 text-right font-mono font-semibold">
                    {formatMoney(annualSales, workspace.currencyCode, workspace.currencyDecimals)}
                  </td>
                </tr>
                <tr>
                  <td className="px-3 py-2 font-medium text-slate-800">
                    Total Direct COGS &amp; Misc
                  </td>
                  {pm.totalDirectCogsAndMiscLocal.map((v, i) => (
                    <td key={i} className="px-2 py-2 text-right font-mono">
                      {Math.round(v).toLocaleString('en-US')}
                    </td>
                  ))}
                  <td className="px-3 py-2 text-right font-mono font-semibold">
                    {formatMoney(annualCogs, workspace.currencyCode, workspace.currencyDecimals)}
                  </td>
                </tr>
                <tr className="bg-emerald-50/70 font-semibold">
                  <td className="px-3 py-2 text-emerald-900">Gross Profit</td>
                  {monthlyGp.map((v, i) => (
                    <td
                      key={i}
                      className={`px-2 py-2 text-right font-mono ${
                        v < 0 ? 'text-rose-700' : 'text-emerald-700'
                      }`}
                    >
                      {Math.round(v).toLocaleString('en-US')}
                    </td>
                  ))}
                  <td
                    className={`px-3 py-2 text-right font-mono ${
                      annualGp < 0 ? 'text-rose-700' : 'text-emerald-700'
                    }`}
                  >
                    {formatMoney(annualGp, workspace.currencyCode, workspace.currencyDecimals)}
                  </td>
                </tr>
                <tr>
                  <td className="px-3 py-2 font-medium text-indigo-700">Gross Margin %</td>
                  {monthlyGmPct.map((pct, i) => (
                    <td key={i} className="px-2 py-2 text-right font-mono text-indigo-700">
                      {pct !== null ? `${pct.toFixed(1)}%` : '—'}
                    </td>
                  ))}
                  <td className="px-3 py-2 text-right font-mono font-semibold text-indigo-700">
                    {gmPct.toFixed(1)}%
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>
      )}

      <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <h3 className="mb-3 text-base font-semibold text-slate-900">
          All Projects Monthly Gross Profit (Country G&amp;A Excluded per BR-09)
        </h3>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="bg-slate-50 uppercase text-slate-500">
              <tr>
                <th className="px-3 py-2">Project</th>
                {MONTHS.map((m) => (
                  <th key={m} className="px-2 py-2 text-right">
                    {m}
                  </th>
                ))}
                <th className="px-3 py-2 text-right">FY Gross Profit</th>
                <th className="px-3 py-2 text-right">GM %</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {workspace.projects.map((p) => {
                const m = workspace.projectMetricsByProjectId[p.id];
                const s = m ? m.salesLocal.reduce((a, b) => a + b, 0) : 0;
                const c = m ? m.totalDirectCogsAndMiscLocal.reduce((a, b) => a + b, 0) : 0;
                const gp = s - c;
                const pct = s > 0 ? (gp / s) * 100 : 0;
                const pMonthlyGp = m
                  ? MONTHS.map((_, i) => (m.salesLocal[i] ?? 0) - (m.totalDirectCogsAndMiscLocal[i] ?? 0))
                  : new Array<number>(12).fill(0);
                return (
                  <tr
                    key={p.id}
                    onClick={() => onSelectProject(p.id)}
                    className="cursor-pointer hover:bg-indigo-50/50"
                  >
                    <td className="px-3 py-2 font-medium text-indigo-700">
                      {p.code} — {p.name}
                    </td>
                    {pMonthlyGp.map((v, i) => (
                      <td
                        key={i}
                        className={`px-2 py-2 text-right font-mono ${
                          v < 0 ? 'text-rose-600' : 'text-slate-800'
                        }`}
                      >
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right font-mono font-semibold text-emerald-700">
                      {formatMoney(gp, workspace.currencyCode, workspace.currencyDecimals)}
                    </td>
                    <td className="px-3 py-2 text-right font-mono">{pct.toFixed(1)}%</td>
                  </tr>
                );
              })}
            </tbody>
            <tfoot className="border-t-2 border-slate-200 bg-indigo-50 font-semibold text-indigo-900">
              <tr>
                <td className="px-3 py-2">TOTAL ALL PROJECTS</td>
                {allProjectsMonthlyGp.map((v, i) => (
                  <td key={i} className="px-2 py-2 text-right font-mono">
                    {Math.round(v).toLocaleString('en-US')}
                  </td>
                ))}
                <td className="px-3 py-2 text-right font-mono">
                  {formatMoney(allProjectsGp, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
                <td className="px-3 py-2 text-right font-mono">{allProjectsGmPct.toFixed(1)}%</td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>
    </div>
  );
}

export function MilestonesInvoicingTab({
  workspace,
  selectedLine,
  canEdit,
  onUpdateLine,
}: {
  workspace: ForecastWorkspaceDto;
  selectedLine: ForecastProjectLineDto | undefined;
  canEdit: boolean;
  onUpdateLine: (next: ForecastProjectLineDto) => void;
}) {
  const queryClient = useQueryClient();
  const [showTaxOverrideForm, setShowTaxOverrideForm] = useState(false);
  const [reqVat, setReqVat] = useState<number>(workspace.taxFx.vatRate);
  const [reqWht, setReqWht] = useState<number>(workspace.taxFx.whtRate);
  const [reqReason, setReqReason] = useState('');
  const [taxBanner, setTaxBanner] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const { data: projectOverrides = [] } = useQuery({
    queryKey: ['project-tax-overrides', selectedLine?.projectId],
    enabled: Boolean(selectedLine?.projectId),
    queryFn: () =>
      apiRequest<
        {
          id: string;
          requestedVatRate: number | null;
          requestedWhtRate: number | null;
          reason: string;
          status: string;
          reviewComments: string | null;
        }[]
      >(`/api/v1/project-tax-overrides?projectId=${selectedLine!.projectId}`),
  });

  const taxOverrideMutation = useMutation({
    mutationFn: () =>
      apiRequest('/api/v1/project-tax-overrides', {
        method: 'POST',
        body: JSON.stringify({
          projectId: selectedLine!.projectId,
          requestedVatRate: reqVat,
          requestedWhtRate: reqWht,
          reason: reqReason,
        }),
      }),
    onSuccess: () => {
      setShowTaxOverrideForm(false);
      setReqReason('');
      setTaxBanner({
        type: 'success',
        text: 'VAT / WHT override request sent to High Board & System Admin for approval.',
      });
      void queryClient.invalidateQueries({
        queryKey: ['project-tax-overrides', selectedLine?.projectId],
      });
    },
    onError: (err) => {
      setTaxBanner({
        type: 'error',
        text: err instanceof ApiError ? err.message : 'Failed to submit VAT / WHT override request.',
      });
    },
  });

  if (!selectedLine) return null;

  const inv = workspace.projectInvoicingByProjectId[selectedLine.projectId];
  const pm = workspace.projectMetricsByProjectId[selectedLine.projectId];
  const project = workspace.projects.find((p) => p.id === selectedLine.projectId);
  const msSum = selectedLine.milestones.reduce((s, m) => s + m.billingPct, 0);
  const vatRate = project?.vatRateOverride ?? workspace.taxFx.vatRate;
  const whtRate = project?.whtRateOverride ?? workspace.taxFx.whtRate;
  const vatAmountLocal = inv
    ? inv.totalInvoicingBeforeVatLocal.map((v) => v * vatRate)
    : new Array<number>(12).fill(0);
  const invoicingInclVatLocal = inv
    ? inv.totalInvoicingBeforeVatLocal.map((v) => v * (1 + vatRate))
    : new Array<number>(12).fill(0);

  return (
    <div className="space-y-6">
      <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="text-base font-semibold text-slate-900">
              Payment Terms &amp; Billing Milestones (BR-10 / BR-11)
            </h3>
            <p className="text-xs text-slate-500">
              Milestones must sum to exactly 100%. Current sum:{' '}
              <strong className={Math.abs(msSum - 1) <= 0.0001 ? 'text-emerald-700' : 'text-rose-700'}>
                {(msSum * 100).toFixed(1)}%
              </strong>
            </p>
          </div>

          <div className="flex items-center gap-2 text-xs">
            <span>Payment Terms:</span>
            <FormattedNumberInput
              min={0}
              maxDecimals={0}
              disabled={!canEdit}
              value={selectedLine.paymentTermsValue}
              onChange={(val) =>
                onUpdateLine({ ...selectedLine, paymentTermsValue: val })
              }
              className="w-16 rounded border border-slate-300 px-2 py-1 text-right"
            />
            <select
              disabled={!canEdit}
              value={selectedLine.paymentTermsUnit}
              onChange={(e) =>
                onUpdateLine({ ...selectedLine, paymentTermsUnit: e.target.value as DurationUnit })
              }
              className="rounded border border-slate-300 px-2 py-1"
            >
              <option value="DAYS">DAYS</option>
              <option value="MONTHS">MONTHS</option>
            </select>
          </div>
        </div>

        <div className="grid gap-3 sm:grid-cols-4">
          {[1, 2, 3, 4].map((slot) => {
            const ms = selectedLine.milestones.find((m) => m.slotOrder === slot) ?? {
              id: `00000000-0000-0000-0000-00000000000${slot}`,
              slotOrder: slot,
              billingPct: 0,
              durationValue: 0,
              durationUnit: 'DAYS' as DurationUnit,
            };

            const updateSlot = (patch: Partial<typeof ms>) => {
              const others = selectedLine.milestones.filter((m) => m.slotOrder !== slot);
              const updated = [...others, { ...ms, ...patch }].sort(
                (a, b) => a.slotOrder - b.slotOrder,
              );
              onUpdateLine({ ...selectedLine, milestones: updated });
            };

            return (
              <div key={slot} className="rounded-lg border border-slate-200 p-3 text-xs">
                <p className="font-semibold text-slate-800">Milestone {slot}</p>
                <div className="mt-2 space-y-2">
                  <div>
                    <label
                      htmlFor={`ms-pct-${slot}`}
                      className="block text-[11px] text-slate-500"
                    >
                      Billing %
                    </label>
                    <FormattedNumberInput
                      id={`ms-pct-${slot}`}
                      min={0}
                      max={100}
                      maxDecimals={0}
                      disabled={!canEdit}
                      value={Math.round(ms.billingPct * 100)}
                      onChange={(val) => updateSlot({ billingPct: val / 100 })}
                      className="mt-0.5 w-full rounded border border-slate-300 px-2 py-1 text-right"
                    />
                  </div>
                  <div className="grid grid-cols-2 gap-1.5">
                    <FormattedNumberInput
                      min={0}
                      maxDecimals={0}
                      disabled={!canEdit}
                      value={ms.durationValue}
                      onChange={(val) => updateSlot({ durationValue: val })}
                      className="rounded border border-slate-300 px-2 py-1 text-right"
                    />
                    <select
                      disabled={!canEdit}
                      value={ms.durationUnit}
                      onChange={(e) => updateSlot({ durationUnit: e.target.value as DurationUnit })}
                      className="rounded border border-slate-300 px-1.5 py-1"
                    >
                      <option value="DAYS">DAYS</option>
                      <option value="MONTHS">MONTHS</option>
                    </select>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      </section>

      {inv && (
        <>
          <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-semibold text-slate-900">
                1. Sales vs. Invoicing Breakdown (Read-Only)
              </h3>
              <div className="flex flex-wrap gap-3 text-xs">
                <span className="rounded-md bg-slate-100 px-2.5 py-1 text-slate-700">
                  FY Sales:{' '}
                  <strong className="font-mono">
                    {formatMoney(inv.totalSalesLocal, workspace.currencyCode, workspace.currencyDecimals)}
                  </strong>
                </span>
                <span className="rounded-md bg-slate-100 px-2.5 py-1 text-slate-700">
                  Invoiced in Year:{' '}
                  <strong className="font-mono">
                    {formatMoney(inv.totalInvoicedInYearLocal, workspace.currencyCode, workspace.currencyDecimals)}
                  </strong>
                </span>
                <span className="rounded-md bg-amber-50 px-2.5 py-1 text-amber-800">
                  Carried to Closing Accrued:{' '}
                  <strong className="font-mono">
                    {formatMoney(inv.carriedToAccruedLocal, workspace.currencyCode, workspace.currencyDecimals)}
                  </strong>
                </span>
              </div>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="bg-slate-50 text-slate-500">
                  <tr>
                    <th className="px-3 py-2">Sales / Invoicing Line</th>
                    {MONTHS.map((m) => (
                      <th key={m} className="px-2 py-2 text-right">
                        {m}
                      </th>
                    ))}
                    <th className="px-3 py-2 text-right">FY Total</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {(
                    [
                      ['Recognized Sales (Before VAT)', pm?.salesLocal ?? new Array<number>(12).fill(0), 'text-slate-800'],
                      ['Invoicing from Current-Year Sales', inv.salesInvoicingLocal, 'text-slate-700'],
                      ['Invoicing from Opening Accrued', inv.accruedInvoicingLocal, 'text-slate-700'],
                      ['Total Invoicing (Before VAT)', inv.totalInvoicingBeforeVatLocal, 'bg-slate-50 font-semibold text-slate-900'],
                      [`VAT (${(vatRate * 100).toFixed(2)}%)`, vatAmountLocal, 'text-slate-600'],
                      ['Total Invoicing (Incl. VAT)', invoicingInclVatLocal, 'bg-indigo-50/70 font-semibold text-indigo-900'],
                    ] as [string, number[], string][]
                  ).map(([label, vals, rowClass]) => (
                    <tr key={label} className={rowClass}>
                      <td className="px-3 py-2 font-medium">{label}</td>
                      {vals.map((v, i) => (
                        <td key={i} className="px-2 py-2 text-right font-mono">
                          {Math.round(v).toLocaleString('en-US')}
                        </td>
                      ))}
                      <td className="px-3 py-2 text-right font-mono font-semibold">
                        {formatMoney(
                          vals.reduce((a, b) => a + b, 0),
                          workspace.currencyCode,
                          workspace.currencyDecimals,
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="space-y-3 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-semibold text-slate-900">
                2. Read-Only AR (Incl. VAT), WHT Payable &amp; Cash Inflow Forecast (BR-19)
              </h3>
              <div className="flex flex-wrap gap-3 text-xs">
                <span className="rounded-md bg-slate-100 px-2.5 py-1 text-slate-700">
                  Opening AR:{' '}
                  <strong className="font-mono">
                    {formatMoney(
                      project?.openingAccountsReceivableLocal ?? 0,
                      workspace.currencyCode,
                      workspace.currencyDecimals,
                    )}
                  </strong>
                </span>
                <span className="rounded-md bg-slate-100 px-2.5 py-1 text-slate-700">
                  Payment Terms:{' '}
                  <strong>
                    {selectedLine.paymentTermsValue} {selectedLine.paymentTermsUnit}
                  </strong>
                </span>
                {(project?.vatRateOverride !== null && project?.vatRateOverride !== undefined) ||
                (project?.whtRateOverride !== null && project?.whtRateOverride !== undefined) ? (
                  <span className="rounded-md bg-indigo-100 px-2.5 py-1 font-medium text-indigo-800">
                    Project Override Active (VAT {(vatRate * 100).toFixed(2)}% / WHT {(whtRate * 100).toFixed(2)}%)
                  </span>
                ) : null}
                {canEdit && (
                  <button
                    type="button"
                    onClick={() => {
                      setReqVat(vatRate);
                      setReqWht(whtRate);
                      setShowTaxOverrideForm((prev) => !prev);
                    }}
                    className="rounded-md border border-indigo-300 bg-indigo-50 px-2.5 py-1 font-medium text-indigo-700 hover:bg-indigo-100"
                  >
                    Request VAT / WHT Change
                  </button>
                )}
              </div>
            </div>

            {taxBanner && (
              <div
                className={`rounded-lg border px-3 py-2 text-xs ${
                  taxBanner.type === 'success'
                    ? 'border-emerald-200 bg-emerald-50 text-emerald-800'
                    : 'border-rose-200 bg-rose-50 text-rose-800'
                }`}
              >
                {taxBanner.text}
              </div>
            )}

            {showTaxOverrideForm && (
              <div className="space-y-3 rounded-lg border border-indigo-200 bg-indigo-50/60 p-3 text-xs">
                <p className="font-semibold text-indigo-900">
                  Request Project VAT / WHT Change (Requires High Board or System Admin Approval)
                </p>
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-4">
                  <div>
                    <label htmlFor="ov-vat" className="block font-medium text-slate-700">
                      Requested VAT (0..1)
                    </label>
                    <FormattedNumberInput
                      id="ov-vat"
                      min={0}
                      max={1}
                      maxDecimals={4}
                      value={reqVat}
                      onChange={(val) => setReqVat(val)}
                      className="mt-1 w-full rounded border border-slate-300 bg-white px-2 py-1 text-right"
                    />
                  </div>
                  <div>
                    <label htmlFor="ov-wht" className="block font-medium text-slate-700">
                      Requested WHT (0..1)
                    </label>
                    <FormattedNumberInput
                      id="ov-wht"
                      min={0}
                      max={1}
                      maxDecimals={4}
                      value={reqWht}
                      onChange={(val) => setReqWht(val)}
                      className="mt-1 w-full rounded border border-slate-300 bg-white px-2 py-1 text-right"
                    />
                  </div>
                  <div className="sm:col-span-2">
                    <label htmlFor="ov-reason" className="block font-medium text-slate-700">
                      Justification (Required)
                    </label>
                    <input
                      id="ov-reason"
                      type="text"
                      value={reqReason}
                      onChange={(e) => setReqReason(e.target.value)}
                      placeholder="Contract / tax exemption reason..."
                      className="mt-1 w-full rounded border border-slate-300 bg-white px-2 py-1"
                    />
                  </div>
                </div>
                <div className="flex justify-end gap-2">
                  <button
                    type="button"
                    onClick={() => setShowTaxOverrideForm(false)}
                    className="rounded border border-slate-300 bg-white px-3 py-1 text-slate-700"
                  >
                    Cancel
                  </button>
                  <button
                    type="button"
                    disabled={!reqReason.trim() || taxOverrideMutation.isPending}
                    onClick={() => taxOverrideMutation.mutate()}
                    className="rounded bg-indigo-600 px-3 py-1 font-medium text-white disabled:opacity-50"
                  >
                    {taxOverrideMutation.isPending ? 'Submitting...' : 'Submit Override Request'}
                  </button>
                </div>
              </div>
            )}

            {projectOverrides.length > 0 && (
              <div className="space-y-1 rounded-lg border border-slate-200 bg-slate-50 p-2.5 text-xs">
                <p className="font-semibold text-slate-700">Project VAT / WHT Override History</p>
                {projectOverrides.map((ov) => (
                  <div key={ov.id} className="flex flex-wrap items-center justify-between gap-2">
                    <span>
                      VAT {ov.requestedVatRate !== null ? `${(ov.requestedVatRate * 100).toFixed(2)}%` : '—'} / WHT{' '}
                      {ov.requestedWhtRate !== null ? `${(ov.requestedWhtRate * 100).toFixed(2)}%` : '—'} —{' '}
                      <span className="text-slate-600">{ov.reason}</span>
                    </span>
                    <span className="rounded-full bg-white px-2 py-0.5 font-medium text-slate-800">
                      {ov.status}
                    </span>
                  </div>
                ))}
              </div>
            )}

            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="bg-slate-50 text-slate-500">
                  <tr>
                    <th className="px-3 py-2">AR / Collections Line</th>
                    {MONTHS.map((m) => (
                      <th key={m} className="px-2 py-2 text-right">
                        {m}
                      </th>
                    ))}
                    <th className="px-3 py-2 text-right">FY Total / Closing</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  <tr>
                    <td className="px-3 py-2 font-medium text-slate-800">
                      AR Additions — Invoicing (Incl. VAT)
                    </td>
                    {invoicingInclVatLocal.map((v, i) => (
                      <td key={i} className="px-2 py-2 text-right font-mono">
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right font-mono font-semibold">
                      {formatMoney(
                        invoicingInclVatLocal.reduce((a, b) => a + b, 0),
                        workspace.currencyCode,
                        workspace.currencyDecimals,
                      )}
                    </td>
                  </tr>
                  <tr>
                    <td className="px-3 py-2 font-medium text-slate-800">
                      WHT Payable ({(whtRate * 100).toFixed(2)}%)
                    </td>
                    {inv.whtPayableLocal.map((v, i) => (
                      <td key={i} className="px-2 py-2 text-right font-mono text-amber-700">
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right font-mono font-semibold text-amber-700">
                      {formatMoney(
                        inv.whtPayableLocal.reduce((a, b) => a + b, 0),
                        workspace.currencyCode,
                        workspace.currencyDecimals,
                      )}
                    </td>
                  </tr>
                  <tr className="bg-emerald-50/70 font-semibold">
                    <td className="px-3 py-2 text-emerald-900">
                      Cash Inflow Forecast (Net Collections)
                    </td>
                    {inv.cashInflowLocal.map((v, i) => (
                      <td key={i} className="px-2 py-2 text-right font-mono text-emerald-700">
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right font-mono text-emerald-700">
                      {formatMoney(
                        inv.cashInflowLocal.reduce((a, b) => a + b, 0),
                        workspace.currencyCode,
                        workspace.currencyDecimals,
                      )}
                    </td>
                  </tr>
                  <tr className="bg-indigo-50/70 font-semibold">
                    <td className="px-3 py-2 text-indigo-900">
                      Accounts Receivable Balance (Incl. VAT)
                    </td>
                    {inv.arInclVatLocal.map((v, i) => (
                      <td key={i} className="px-2 py-2 text-right font-mono text-indigo-900">
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-2 text-right font-mono text-indigo-900">
                      {formatMoney(
                        inv.arInclVatLocal[11] ?? 0,
                        workspace.currencyCode,
                        workspace.currencyDecimals,
                      )}{' '}
                      <span className="text-[10px] font-normal text-indigo-700">(Dec)</span>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </section>
        </>
      )}
    </div>
  );
}

const EXCEL_GA_ORDER = [
  'flat rent',
  'bank charges',
  'bonus',
  'mobile charge',
  'internet and server expenses',
  'consultancy local',
  'consultancy expat',
  'daily labor expense',
  'donation expenses',
  'flight ticket & visa expenses',
  'fuel expenses',
  'kitchen supplies expenses',
  'car maintenance & repair',
  'material expenses',
  'medical expenses',
  'posting & stamps expenses',
  'warehouse rent expenses',
  'salaries expenses',
  'salaries tax expenses',
  'stationary expenses',
  'taxes expenses',
  'tips expenses',
  'other transportation',
  'electricity consumption& water',
  'other expenses',
  'financial documentation expenses',
  'financial audit expenses',
  'medical insurance expenses',
  'office rent expenses',
];

function normalizeGaKey(category: string): string {
  return category.trim().toLowerCase().replace(/\s+/g, ' ');
}

function isConsultancyExpat(category: string): boolean {
  return normalizeGaKey(category) === 'consultancy expat';
}

export function CountryGaTab({
  workspace,
  gaLines,
  canEdit,
  onUpdateGaLines,
  onOpenAddGa,
  onReload,
}: {
  workspace: ForecastWorkspaceDto;
  gaLines: GaLineDto[];
  canEdit: boolean;
  onUpdateGaLines: (next: GaLineDto[]) => void;
  onOpenAddGa: () => void;
  onReload: () => void;
}) {
  const monthlyCountrySales = MONTHS.map((_, m) => {
    let sum = workspace.otherRevenue?.salesLocal[m] ?? 0;
    for (const p of workspace.projects) {
      sum += workspace.projectMetricsByProjectId[p.id]?.salesLocal[m] ?? 0;
    }
    return sum;
  });

  const getEffectiveGaMonthly = (ga: GaLineDto): number[] =>
    isConsultancyExpat(ga.category)
      ? monthlyCountrySales.map((s) => Math.round(0.03 * s * 100) / 100)
      : ga.monthlyAmountLocal;

  const orderedGaLines = gaLines
    .map((ga, origIdx) => {
      const rank = EXCEL_GA_ORDER.indexOf(normalizeGaKey(ga.category));
      return { ga, origIdx, rank: rank === -1 ? Number.MAX_SAFE_INTEGER : rank };
    })
    .sort((a, b) => (a.rank !== b.rank ? a.rank - b.rank : a.origIdx - b.origIdx));

  const gaLinesMonthly = new Array<number>(12).fill(0);
  for (const ga of gaLines) {
    const eff = getEffectiveGaMonthly(ga);
    for (let m = 0; m < 12; m++) {
      gaLinesMonthly[m] += eff[m] ?? 0;
    }
  }

  const gaStaffLines = workspace.resourceLines.filter((r) => r.allocationType === 'GA');
  const gaStaffMonthly = new Array<number>(12).fill(0);
  for (const r of gaStaffLines) {
    const start = Math.max(0, Math.min(11, r.startMonth));
    const end = Math.max(start, Math.min(11, r.endMonth));
    const baseMonthly =
      r.netSalaryLocal + r.salaryTaxLocal + r.socInsEmpLocal + r.socInsCoLocal;
    for (let m = 0; m < 12; m++) {
      if (m >= start && m <= end) gaStaffMonthly[m] += baseMonthly;
      if (r.trainingMonth === m) gaStaffMonthly[m] += r.trainingAmountLocal;
      if (r.coursesMonth === m) gaStaffMonthly[m] += r.coursesAmountLocal;
    }
  }

  const totalGaMonthly = MONTHS.map((_, m) => gaLinesMonthly[m] + gaStaffMonthly[m]);
  const gaLinesFy = gaLinesMonthly.reduce((a, b) => a + b, 0);
  const gaStaffFy = gaStaffMonthly.reduce((a, b) => a + b, 0);
  const totalGaFy = gaLinesFy + gaStaffFy;
  const totalSales = workspace.pnlSummary.totalSales;
  const pctOfSales = (amt: number) => (totalSales > 0 ? (amt / totalSales) * 100 : 0);

  return (
    <div className="space-y-6">
      <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="rounded-xl border border-slate-200 bg-white p-4">
          <p className="text-xs text-slate-500">Total Country G&amp;A (FY)</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {formatMoney(totalGaFy, workspace.currencyCode, workspace.currencyDecimals)}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4">
          <p className="text-xs text-slate-500">Monthly Average G&amp;A</p>
          <p className="mt-1 text-lg font-semibold text-slate-900">
            {formatMoney(totalGaFy / 12, workspace.currencyCode, workspace.currencyDecimals)}
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4">
          <p className="text-xs text-slate-500">G&amp;A % of Country Sales</p>
          <p className="mt-1 text-lg font-semibold text-indigo-700">
            {pctOfSales(totalGaFy).toFixed(1)}%
          </p>
        </div>
        <div className="rounded-xl border border-slate-200 bg-white p-4">
          <p className="text-xs text-slate-500">G&amp;A Breakdown</p>
          <p className="mt-1 text-sm font-semibold text-slate-900">
            {gaLines.length} Expense Lines • {gaStaffLines.length} Staff
          </p>
        </div>
      </section>

      <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h3 className="text-base font-semibold text-slate-900">
              Country G&amp;A ({gaLines.length}) — Counted Once at Country Net Profit
            </h3>
            <p className="text-xs text-slate-500">
              Exact Excel sheet order with frozen columns and month headers (BR-09).
            </p>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              disabled={!canEdit}
              onClick={onOpenAddGa}
              className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white disabled:opacity-40"
            >
              <Plus className="h-3.5 w-3.5" aria-hidden="true" />
              <span>Add G&amp;A Line</span>
            </button>
            <DataEntryToolbar
              datasetName="COUNTRY_GA"
              countryCode={workspace.countryCode}
              fiscalYear={workspace.fiscalYear}
              canEdit={canEdit}
              onImported={onReload}
            />
          </div>
        </div>

        <div className="max-h-[65vh] overflow-auto rounded-lg border border-slate-200">
          <table className="w-full border-separate border-spacing-0 text-left text-xs">
            <thead className="sticky top-0 z-30 bg-slate-50 text-slate-600">
              <tr>
                <th className="sticky left-0 z-40 w-[130px] min-w-[130px] border-b border-slate-200 bg-slate-50 px-2 py-2.5">
                  Department
                </th>
                <th className="sticky left-[130px] z-40 w-[210px] min-w-[210px] border-b border-slate-200 bg-slate-50 px-2 py-2.5">
                  Category
                </th>
                <th className="sticky left-[340px] z-40 w-[95px] min-w-[95px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2.5">
                  QB
                </th>
                {MONTHS.map((m) => (
                  <th
                    key={m}
                    className="border-b border-slate-200 bg-slate-50 px-1.5 py-2.5 text-right"
                  >
                    {m}
                  </th>
                ))}
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2.5 text-right">
                  FY Total
                </th>
                <th className="border-b border-slate-200 bg-slate-50 px-2 py-2.5 text-right">
                  % Sales
                </th>
              </tr>
            </thead>
            <tbody>
              {orderedGaLines.map(({ ga, origIdx }) => {
                const isAuto = isConsultancyExpat(ga.category);
                const effMonthly = getEffectiveGaMonthly(ga);
                const rowFy = effMonthly.reduce((a, b) => a + b, 0);
                return (
                  <tr key={ga.id} className={isAuto ? 'bg-indigo-50/25' : 'hover:bg-slate-50/60'}>
                    <td className="sticky left-0 z-20 w-[130px] min-w-[130px] border-b border-slate-100 bg-white px-2 py-1.5 font-medium">
                      {ga.department}
                    </td>
                    <td className="sticky left-[130px] z-20 w-[210px] min-w-[210px] border-b border-slate-100 bg-white px-2 py-1.5">
                      <span>{ga.category}</span>
                      {isAuto && (
                        <span className="ml-1.5 inline-block rounded bg-indigo-50 px-1.5 py-0.5 text-[10px] font-medium text-indigo-700">
                          3% × Sales
                        </span>
                      )}
                    </td>
                    <td className="sticky left-[340px] z-20 w-[95px] min-w-[95px] border-b border-r-2 border-slate-200 bg-white px-2 py-1.5 font-mono">
                      {ga.qbAccountCode}
                    </td>
                    {MONTHS.map((_, mIdx) => (
                      <td key={mIdx} className="border-b border-slate-100 px-1 py-1.5 text-right">
                        {isAuto ? (
                          <span
                            title="Auto-calculated: 0.03 × Monthly Country Sales"
                            className="inline-block w-24 px-1.5 py-1 text-right font-mono text-indigo-900"
                          >
                            {Math.round(effMonthly[mIdx] ?? 0).toLocaleString('en-US')}
                          </span>
                        ) : (
                          <FormattedNumberInput
                            min={0}
                            maxDecimals={2}
                            disabled={!canEdit}
                            value={ga.monthlyAmountLocal[mIdx] ?? 0}
                            onChange={(val) => {
                              const nextMonthly = [...ga.monthlyAmountLocal];
                              nextMonthly[mIdx] = val;
                              const next = [...gaLines];
                              next[origIdx] = { ...ga, monthlyAmountLocal: nextMonthly };
                              onUpdateGaLines(next);
                            }}
                            className="w-24 rounded border border-slate-300 px-1.5 py-1 text-right font-mono"
                          />
                        )}
                      </td>
                    ))}
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold">
                      {formatMoney(rowFy, workspace.currencyCode, workspace.currencyDecimals)}
                    </td>
                    <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono text-slate-600">
                      {pctOfSales(rowFy).toFixed(1)}%
                    </td>
                  </tr>
                );
              })}
            </tbody>
            <tfoot className="sticky bottom-0 z-30 font-mono text-xs">
              <tr className="bg-slate-100 font-semibold text-slate-800">
                <td
                  colSpan={3}
                  className="sticky left-0 z-40 border-t-2 border-r-2 border-slate-200 bg-slate-100 px-2 py-2 font-sans"
                >
                  Subtotal — G&amp;A Expense Lines
                </td>
                {gaLinesMonthly.map((v, i) => (
                  <td
                    key={i}
                    className="border-t-2 border-slate-200 bg-slate-100 px-1.5 py-2 text-right"
                  >
                    {Math.round(v).toLocaleString('en-US')}
                  </td>
                ))}
                <td className="border-t-2 border-slate-200 bg-slate-100 px-2 py-2 text-right">
                  {formatMoney(gaLinesFy, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
                <td className="border-t-2 border-slate-200 bg-slate-100 px-2 py-2 text-right">
                  {pctOfSales(gaLinesFy).toFixed(1)}%
                </td>
              </tr>
              <tr className="bg-slate-50 text-slate-700">
                <td
                  colSpan={3}
                  className="sticky left-0 z-40 border-t border-r-2 border-slate-200 bg-slate-50 px-2 py-2 font-sans"
                >
                  G&amp;A Allocated Staff ({gaStaffLines.length} Resources)
                </td>
                {gaStaffMonthly.map((v, i) => (
                  <td
                    key={i}
                    className="border-t border-slate-200 bg-slate-50 px-1.5 py-2 text-right"
                  >
                    {Math.round(v).toLocaleString('en-US')}
                  </td>
                ))}
                <td className="border-t border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  {formatMoney(gaStaffFy, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
                <td className="border-t border-slate-200 bg-slate-50 px-2 py-2 text-right">
                  {pctOfSales(gaStaffFy).toFixed(1)}%
                </td>
              </tr>
              <tr className="bg-indigo-50 font-semibold text-indigo-900">
                <td
                  colSpan={3}
                  className="sticky left-0 z-40 border-t border-r-2 border-indigo-200 bg-indigo-50 px-2 py-2 font-sans"
                >
                  TOTAL COUNTRY G&amp;A
                </td>
                {totalGaMonthly.map((v, i) => (
                  <td
                    key={i}
                    className="border-t border-indigo-200 bg-indigo-50 px-1.5 py-2 text-right"
                  >
                    {Math.round(v).toLocaleString('en-US')}
                  </td>
                ))}
                <td className="border-t border-indigo-200 bg-indigo-50 px-2 py-2 text-right">
                  {formatMoney(totalGaFy, workspace.currencyCode, workspace.currencyDecimals)}
                </td>
                <td className="border-t border-indigo-200 bg-indigo-50 px-2 py-2 text-right">
                  {pctOfSales(totalGaFy).toFixed(1)}%
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>
    </div>
  );
}

export function CashFlowTab({
  workspace,
  cashFlowInput,
  canEdit,
  onUpdateCashFlow,
}: {
  workspace: ForecastWorkspaceDto;
  cashFlowInput: CashFlowInputDto;
  canEdit: boolean;
  onUpdateCashFlow: (next: CashFlowInputDto) => void;
}) {
  const [inUsd, setInUsd] = useState(false);

  const fxRate = workspace.taxFx.fxRateToUsd > 0 ? workspace.taxFx.fxRateToUsd : 1;
  const fxDivisor = inUsd ? fxRate : 1;
  const currency = inUsd ? 'USD' : workspace.currencyCode;
  const decimals = inUsd ? 2 : workspace.currencyDecimals;

  const fmtCell = (val: number) => {
    const scaled = val / fxDivisor;
    return scaled.toLocaleString('en-US', {
      minimumFractionDigits: decimals,
      maximumFractionDigits: decimals,
    });
  };

  const fmtTotal = (val: number) => formatMoney(val / fxDivisor, currency, decimals);

  // Live-recalculate 12-month Cash Flow Statement from workspace operating rows + editable inputs
  const computedRows = MONTHS.map((_, idx) => {
    const base = workspace.cashFlowRows[idx];
    const invoicingAfterVat = base?.invoicingAfterVat ?? 0;
    const operatingInflow = base?.operatingInflow ?? 0;
    const operatingOutflow = base?.operatingOutflow ?? 0;
    const netOperatingCashFlow = operatingInflow - operatingOutflow;
    const financeInflow = cashFlowInput.financeInflowLocal[idx] ?? 0;
    const financeOutflow = cashFlowInput.financeOutflowLocal[idx] ?? 0;
    const netFinancingCashFlow = financeInflow - financeOutflow;
    const investingOutflow = cashFlowInput.investingOutflowLocal[idx] ?? 0;
    const netInvestingCashFlow = -investingOutflow;
    const netCashFlow = netOperatingCashFlow + netFinancingCashFlow + netInvestingCashFlow;
    return {
      monthIndex: idx,
      invoicingAfterVat,
      operatingInflow,
      operatingOutflow,
      netOperatingCashFlow,
      financeInflow,
      financeOutflow,
      netFinancingCashFlow,
      investingOutflow,
      netInvestingCashFlow,
      netCashFlow,
      openingCash: 0,
      closingCash: 0,
    };
  });

  let runningCash = cashFlowInput.openingCashLocal;
  for (const row of computedRows) {
    row.openingCash = runningCash;
    row.closingCash = runningCash + row.netCashFlow;
    runningCash = row.closingCash;
  }

  const sumBy = (selector: (r: (typeof computedRows)[number]) => number) =>
    computedRows.reduce((acc, r) => acc + selector(r), 0);

  const fyInvoicing = sumBy((r) => r.invoicingAfterVat);
  const fyOpInflow = sumBy((r) => r.operatingInflow);
  const fyOpOutflow = sumBy((r) => r.operatingOutflow);
  const fyNetOp = sumBy((r) => r.netOperatingCashFlow);
  const fyFinIn = sumBy((r) => r.financeInflow);
  const fyFinOut = sumBy((r) => r.financeOutflow);
  const fyNetFin = sumBy((r) => r.netFinancingCashFlow);
  const fyInvOut = sumBy((r) => r.investingOutflow);
  const fyNetInv = sumBy((r) => r.netInvestingCashFlow);
  const fyNetCf = sumBy((r) => r.netCashFlow);
  const decEndingCash = computedRows[11]?.closingCash ?? cashFlowInput.openingCashLocal;

  const updateMonthArray = (
    field: 'financeInflowLocal' | 'financeOutflowLocal' | 'investingOutflowLocal',
    monthIdx: number,
    val: number,
  ) => {
    const next = [...cashFlowInput[field]];
    while (next.length < 12) next.push(0);
    next[monthIdx] = val;
    onUpdateCashFlow({ ...cashFlowInput, [field]: next });
  };

  const editableLocal = canEdit && !inUsd;

  return (
    <section className="space-y-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h3 className="text-base font-semibold text-slate-900">
            Cash Flow Inputs &amp; 12-Month Statement
          </h3>
          <p className="text-xs text-slate-500">
            Operating cash flows come from project invoicing &amp; costs; edit Opening Cash, Financing, and Investing rows in {workspace.currencyCode}.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <div className="flex items-center gap-2 text-xs">
            <label htmlFor="cf-open-cash" className="font-medium text-slate-700">
              Opening Cash ({workspace.currencyCode}):
            </label>
            <FormattedNumberInput
              id="cf-open-cash"
              allowNegative
              maxDecimals={2}
              disabled={!editableLocal}
              value={cashFlowInput.openingCashLocal}
              onChange={(val) =>
                onUpdateCashFlow({ ...cashFlowInput, openingCashLocal: val })
              }
              className="w-36 rounded border border-slate-300 px-2.5 py-1 text-right font-mono disabled:bg-slate-50"
            />
          </div>

          <div className="inline-flex rounded-lg border border-slate-200 bg-slate-50 p-0.5 text-xs">
            <button
              type="button"
              onClick={() => setInUsd(false)}
              className={`rounded-md px-2.5 py-1 font-medium transition ${
                !inUsd ? 'bg-white text-slate-900 shadow-sm' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              {workspace.currencyCode}
            </button>
            <button
              type="button"
              onClick={() => setInUsd(true)}
              className={`rounded-md px-2.5 py-1 font-medium transition ${
                inUsd ? 'bg-white text-slate-900 shadow-sm' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              USD
            </button>
          </div>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <div className="rounded-lg border border-slate-200 bg-slate-50 p-3">
          <div className="text-[11px] font-medium uppercase tracking-wide text-slate-500">
            Opening Cash (Jan)
          </div>
          <div className="mt-1 font-mono text-sm font-semibold text-slate-900">
            {fmtTotal(cashFlowInput.openingCashLocal)}
          </div>
        </div>
        <div className="rounded-lg border border-emerald-200 bg-emerald-50/60 p-3">
          <div className="text-[11px] font-medium uppercase tracking-wide text-emerald-700">
            FY Operating Inflow
          </div>
          <div className="mt-1 font-mono text-sm font-semibold text-emerald-900">
            {fmtTotal(fyOpInflow)}
          </div>
        </div>
        <div className="rounded-lg border border-rose-200 bg-rose-50/60 p-3">
          <div className="text-[11px] font-medium uppercase tracking-wide text-rose-700">
            FY Operating Outflow
          </div>
          <div className="mt-1 font-mono text-sm font-semibold text-rose-900">
            {fmtTotal(fyOpOutflow)}
          </div>
        </div>
        <div className="rounded-lg border border-sky-200 bg-sky-50/60 p-3">
          <div className="text-[11px] font-medium uppercase tracking-wide text-sky-700">
            FY Net Fin &amp; Inv CF
          </div>
          <div className="mt-1 font-mono text-sm font-semibold text-sky-900">
            {fmtTotal(fyNetFin + fyNetInv)}
          </div>
        </div>
        <div className="rounded-lg border border-indigo-200 bg-indigo-50/70 p-3">
          <div className="text-[11px] font-medium uppercase tracking-wide text-indigo-700">
            Dec Ending Cash Balance
          </div>
          <div className="mt-1 font-mono text-sm font-bold text-indigo-900">
            {fmtTotal(decEndingCash)}
          </div>
        </div>
      </div>

      <div className="overflow-x-auto rounded-lg border border-slate-200">
        <table className="min-w-[1200px] w-full text-left text-xs">
          <thead className="bg-slate-50 text-slate-600">
            <tr>
              <th className="sticky left-0 z-10 min-w-[230px] border-b border-r border-slate-200 bg-slate-50 px-3 py-2 font-semibold">
                Cash Flow Line ({currency})
              </th>
              {MONTHS.map((m) => (
                <th key={m} className="border-b border-slate-200 px-2.5 py-2 text-right font-semibold">
                  {m}
                </th>
              ))}
              <th className="border-b border-l border-slate-200 bg-slate-100 px-3 py-2 text-right font-semibold text-slate-800">
                FY Total / End
              </th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-slate-700">
                Invoicing Target (Incl. VAT)
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-2.5 py-2 text-right font-mono text-slate-600">
                  {fmtCell(r.invoicingAfterVat)}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-slate-800">
                {fmtCell(fyInvoicing)}
              </td>
            </tr>

            <tr className="bg-slate-50/60">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-slate-50 px-3 py-2 font-semibold text-slate-800">
                Starting Cash Balance
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-2.5 py-2 text-right font-mono font-medium text-slate-800">
                  {fmtCell(r.openingCash)}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-100 px-3 py-2 text-right font-mono font-semibold text-slate-800">
                {fmtCell(cashFlowInput.openingCashLocal)}
              </td>
            </tr>

            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-emerald-700">
                Total Operation Cash Inflow
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-2.5 py-2 text-right font-mono text-emerald-700">
                  {fmtCell(r.operatingInflow)}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-emerald-800">
                {fmtCell(fyOpInflow)}
              </td>
            </tr>

            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-rose-700">
                Total Operation Cash Outflow
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-2.5 py-2 text-right font-mono text-rose-700">
                  {fmtCell(r.operatingOutflow)}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-rose-800">
                {fmtCell(fyOpOutflow)}
              </td>
            </tr>

            <tr className="bg-emerald-50/40 font-semibold">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-emerald-50 px-3 py-2 text-slate-900">
                Net Operation Cash Flow
              </td>
              {computedRows.map((r) => (
                <td
                  key={r.monthIndex}
                  className={`px-2.5 py-2 text-right font-mono ${
                    r.netOperatingCashFlow < 0 ? 'text-rose-700' : 'text-emerald-800'
                  }`}
                >
                  {fmtCell(r.netOperatingCashFlow)}
                </td>
              ))}
              <td
                className={`border-l border-slate-200 bg-emerald-50 px-3 py-2 text-right font-mono ${
                  fyNetOp < 0 ? 'text-rose-700' : 'text-emerald-900'
                }`}
              >
                {fmtCell(fyNetOp)}
              </td>
            </tr>

            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-slate-800">
                Total Finance Cash Inflow
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-1.5 py-1.5 text-right font-mono">
                  {editableLocal ? (
                    <FormattedNumberInput
                      aria-label={`Finance Cash Inflow ${MONTHS[r.monthIndex]}`}
                      min={0}
                      maxDecimals={2}
                      value={r.financeInflow}
                      onChange={(val) => updateMonthArray('financeInflowLocal', r.monthIndex, val)}
                      className="w-24 rounded border border-slate-300 px-1.5 py-1 text-right font-mono text-xs"
                    />
                  ) : (
                    <span className="px-1 text-slate-700">{fmtCell(r.financeInflow)}</span>
                  )}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-slate-900">
                {fmtCell(fyFinIn)}
              </td>
            </tr>

            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-slate-800">
                Total Finance Cash Outflow
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-1.5 py-1.5 text-right font-mono">
                  {editableLocal ? (
                    <FormattedNumberInput
                      aria-label={`Finance Cash Outflow ${MONTHS[r.monthIndex]}`}
                      min={0}
                      maxDecimals={2}
                      value={r.financeOutflow}
                      onChange={(val) => updateMonthArray('financeOutflowLocal', r.monthIndex, val)}
                      className="w-24 rounded border border-slate-300 px-1.5 py-1 text-right font-mono text-xs"
                    />
                  ) : (
                    <span className="px-1 text-slate-700">{fmtCell(r.financeOutflow)}</span>
                  )}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-slate-900">
                {fmtCell(fyFinOut)}
              </td>
            </tr>

            <tr className="bg-sky-50/40 font-semibold">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-sky-50 px-3 py-2 text-slate-900">
                Net Finance Cash Flow
              </td>
              {computedRows.map((r) => (
                <td
                  key={r.monthIndex}
                  className={`px-2.5 py-2 text-right font-mono ${
                    r.netFinancingCashFlow < 0 ? 'text-rose-700' : 'text-sky-900'
                  }`}
                >
                  {fmtCell(r.netFinancingCashFlow)}
                </td>
              ))}
              <td
                className={`border-l border-slate-200 bg-sky-50 px-3 py-2 text-right font-mono ${
                  fyNetFin < 0 ? 'text-rose-700' : 'text-sky-900'
                }`}
              >
                {fmtCell(fyNetFin)}
              </td>
            </tr>

            <tr className="bg-white">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-white px-3 py-2 font-medium text-slate-800">
                Total Investing Cash Outflow
              </td>
              {computedRows.map((r) => (
                <td key={r.monthIndex} className="px-1.5 py-1.5 text-right font-mono">
                  {editableLocal ? (
                    <FormattedNumberInput
                      aria-label={`Investing Cash Outflow ${MONTHS[r.monthIndex]}`}
                      min={0}
                      maxDecimals={2}
                      value={r.investingOutflow}
                      onChange={(val) => updateMonthArray('investingOutflowLocal', r.monthIndex, val)}
                      className="w-24 rounded border border-slate-300 px-1.5 py-1 text-right font-mono text-xs"
                    />
                  ) : (
                    <span className="px-1 text-slate-700">{fmtCell(r.investingOutflow)}</span>
                  )}
                </td>
              ))}
              <td className="border-l border-slate-200 bg-slate-50 px-3 py-2 text-right font-mono font-semibold text-slate-900">
                {fmtCell(fyInvOut)}
              </td>
            </tr>

            <tr className="bg-sky-50/40 font-semibold">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-sky-50 px-3 py-2 text-slate-900">
                Net Investing Cash Flow
              </td>
              {computedRows.map((r) => (
                <td
                  key={r.monthIndex}
                  className={`px-2.5 py-2 text-right font-mono ${
                    r.netInvestingCashFlow < 0 ? 'text-rose-700' : 'text-slate-800'
                  }`}
                >
                  {fmtCell(r.netInvestingCashFlow)}
                </td>
              ))}
              <td
                className={`border-l border-slate-200 bg-sky-50 px-3 py-2 text-right font-mono ${
                  fyNetInv < 0 ? 'text-rose-700' : 'text-slate-900'
                }`}
              >
                {fmtCell(fyNetInv)}
              </td>
            </tr>

            <tr className="bg-slate-100/70 font-semibold">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-slate-100 px-3 py-2 text-slate-900">
                Net Cash Flow
              </td>
              {computedRows.map((r) => (
                <td
                  key={r.monthIndex}
                  className={`px-2.5 py-2 text-right font-mono ${
                    r.netCashFlow < 0 ? 'text-rose-700' : 'text-emerald-800'
                  }`}
                >
                  {fmtCell(r.netCashFlow)}
                </td>
              ))}
              <td
                className={`border-l border-slate-200 bg-slate-200/70 px-3 py-2 text-right font-mono ${
                  fyNetCf < 0 ? 'text-rose-700' : 'text-emerald-900'
                }`}
              >
                {fmtCell(fyNetCf)}
              </td>
            </tr>

            <tr className="bg-indigo-50/70 font-bold">
              <td className="sticky left-0 z-10 border-r border-slate-200 bg-indigo-50 px-3 py-2.5 text-indigo-950">
                Ending Cash Balance
              </td>
              {computedRows.map((r) => (
                <td
                  key={r.monthIndex}
                  className={`px-2.5 py-2.5 text-right font-mono ${
                    r.closingCash < 0 ? 'text-rose-700' : 'text-indigo-800'
                  }`}
                >
                  {fmtCell(r.closingCash)}
                </td>
              ))}
              <td
                className={`border-l border-slate-200 bg-indigo-100 px-3 py-2.5 text-right font-mono ${
                  decEndingCash < 0 ? 'text-rose-700' : 'text-indigo-950'
                }`}
              >
                {fmtCell(decEndingCash)}
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  );
}
