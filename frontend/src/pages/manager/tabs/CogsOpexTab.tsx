import { Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { FormattedNumberInput } from '../../../components/common/FormattedNumberInput';
import { DataEntryToolbar } from '../../../components/ingestion/DataEntryToolbar';
import {
  MONTHS,
  formatMoney,
  type ForecastProjectLineDto,
  type ForecastWorkspaceDto,
  type ProjectSummaryDto,
  type ResourceAllocationType,
  type ResourceLineDto,
} from '../../../types/forecast';

const ALLOWED_MISC_QB_CODES: { code: string; label: string }[] = [
  { code: '2004', label: '2004 — Bank charges' },
  { code: '2005', label: '2005 — Bonus' },
  { code: '2007', label: '2007 — Commissions' },
  { code: '20082', label: '20082 — Fixed telephone' },
  { code: '20083', label: '20083 — Internet & server' },
  { code: '20091', label: '20091 — Consultancy Local' },
  { code: '20092', label: '20092 — Consultancy Expat' },
  { code: '2011', label: '2011 — Customs clearance' },
  { code: '2012', label: '2012 — Daily Labor Expense' },
  { code: '2013', label: '2013 — Declaration expenses' },
  { code: '2016', label: '2016 — Flight Ticket & Visa' },
  { code: '2018', label: '2018 — Hospitality' },
  { code: '20201', label: '20201 — Computer maintenance' },
  { code: '20202', label: '20202 — Software' },
  { code: '2021', label: '2021 — Kitchen supplies' },
  { code: '2022', label: '2022 — Legalities' },
  { code: '20231', label: '20231 — Car maintenance' },
  { code: '20232', label: '20232 — Equipment maintenance' },
  { code: '20233', label: '20233 — Furniture maintenance' },
  { code: '2026', label: '2026 — Overtime' },
  { code: '2027', label: '2027 — Parking' },
  { code: '2028', label: '2028 — Posting & Stamps' },
  { code: '20292', label: '20292 — Warehouse rent' },
  { code: '20293', label: '20293 — Equipment rent' },
  { code: '20323', label: '20323 — Colleague Box' },
  { code: '2033', label: '2033 — Stationary' },
  { code: '2036', label: '2036 — Tips expenses' },
  { code: '20372', label: '20372 — Other delivery' },
  { code: '20373', label: '20373 — Transit Traffic' },
  { code: '20374', label: '20374 — Other transportation' },
  { code: '2038', label: '2038 — Electricity & water' },
  { code: '2039', label: '2039 — Cleaning' },
  { code: '2040', label: '2040 — Depreciation' },
  { code: '2041', label: '2041 — Other Direct Expenses' },
  { code: '2043', label: '2043 — CSI Expenses' },
  { code: '2044', label: '2044 — Penalties' },
];

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000';

interface CogsOpexTabProps {
  workspace: ForecastWorkspaceDto;
  selectedProject: ProjectSummaryDto | undefined;
  selectedLine: ForecastProjectLineDto | undefined;
  canEdit: boolean;
  onUpdateResources: (next: ResourceLineDto[]) => void;
  onUpdateProjectLine: (next: ForecastProjectLineDto) => void;
  onReload: () => void;
}

export function CogsOpexTab({
  workspace,
  selectedProject,
  selectedLine,
  canEdit,
  onUpdateResources,
  onUpdateProjectLine,
  onReload,
}: CogsOpexTabProps) {
  const [summaryMode, setSummaryMode] = useState<'BUCKETS' | 'QB51'>('BUCKETS');
  const [activeOnlyQb, setActiveOnlyQb] = useState(true);
  const [subTab, setSubTab] = useState<'RESOURCES' | 'SUBCO' | 'MATERIAL' | 'OTHERS' | 'MISC'>(
    'RESOURCES',
  );
  const [resFilter, setResFilter] = useState<'PROJECT' | 'UNASSIGNED' | 'ALL'>('PROJECT');

  if (!selectedProject || !selectedLine) {
    return (
      <div className="rounded-xl border border-slate-200 bg-white p-6 text-sm text-slate-500">
        Select a project to view or edit COGS &amp; Other OpEx.
      </div>
    );
  }

  const metrics = workspace.projectMetricsByProjectId[selectedProject.id];
  const unassignedCount = workspace.resourceLines.filter(
    (r) => r.allocationType === 'UNASSIGNED',
  ).length;

  const filteredResources = workspace.resourceLines.filter((r) => {
    if (resFilter === 'PROJECT') return r.projectId === selectedProject.id;
    if (resFilter === 'UNASSIGNED') return r.allocationType === 'UNASSIGNED';
    return true;
  });

  const handleAssignResource = (resId: string, value: string) => {
    const next = workspace.resourceLines.map((r) => {
      if (r.id !== resId) return r;
      if (value === 'UNASSIGNED' || value === 'GA') {
        return { ...r, allocationType: value as ResourceAllocationType, projectId: null };
      }
      return { ...r, allocationType: 'PROJECT' as ResourceAllocationType, projectId: value };
    });
    onUpdateResources(next);
  };

  const projectResources = workspace.resourceLines.filter(
    (r) => r.allocationType === 'PROJECT' && r.projectId === selectedProject.id,
  );

  const resourceDetails = {
    netSalary: new Array<number>(12).fill(0),
    salaryTax: new Array<number>(12).fill(0),
    socInsCo: new Array<number>(12).fill(0),
    socInsEmp: new Array<number>(12).fill(0),
    trainingCourses: new Array<number>(12).fill(0),
  };

  for (const r of projectResources) {
    const start = Math.max(0, Math.min(11, r.startMonth));
    const end = Math.max(start, Math.min(11, r.endMonth));
    for (let m = 0; m < 12; m++) {
      if (m >= start && m <= end) {
        resourceDetails.netSalary[m] += r.netSalaryLocal;
        resourceDetails.salaryTax[m] += r.salaryTaxLocal;
        resourceDetails.socInsCo[m] += r.socInsCoLocal;
        resourceDetails.socInsEmp[m] += r.socInsEmpLocal;
      }
      if (r.trainingMonth === m) resourceDetails.trainingCourses[m] += r.trainingAmountLocal;
      if (r.coursesMonth === m) resourceDetails.trainingCourses[m] += r.coursesAmountLocal;
    }
  }

  const mergedQb: Record<string, number[]> = { ...(metrics?.qb51Breakdown ?? {}) };
  mergedQb['2030'] = resourceDetails.netSalary;
  mergedQb['2031'] = resourceDetails.salaryTax;
  mergedQb['20321'] = resourceDetails.socInsCo;
  mergedQb['20322'] = resourceDetails.socInsEmp;
  mergedQb['2010'] = resourceDetails.trainingCourses;

  const QB_LABELS: Record<string, string> = {
    '2010': '2010 — Courses & Training (Resources)',
    '2024': '2024 — Materials',
    '2030': '2030 — Salaries Expenses (Resources)',
    '2031': '2031 — Salaries Tax Expenses (Resources)',
    '20321': '20321 — Company Share Soc. Ins. (Resources)',
    '20322': '20322 — Employee Share Soc. Ins. (Resources)',
    '2034': '2034 — Subcontractors',
  };

  const qbEntries = Object.entries(mergedQb)
    .filter(([, arr]) => (activeOnlyQb ? arr.some((v) => v !== 0) : true))
    .sort(([a], [b]) => a.localeCompare(b));

  const qbTotalsMonthly = new Array<number>(12).fill(0);
  for (const [, arr] of qbEntries) {
    for (let m = 0; m < 12; m++) {
      qbTotalsMonthly[m] += arr[m] ?? 0;
    }
  }

  return (
    <div className="space-y-6">
      {/* Top Read-Only Summary Card (BR-15) */}
      <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="text-sm font-semibold text-slate-900">
              Read-Only COGS &amp; Misc Summary — {selectedProject.code}
            </h3>
            <p className="text-xs text-slate-500">
              Auto-calculated from the 5 input sheets below (BR-15). Direct overrides disabled.
            </p>
          </div>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setSummaryMode('BUCKETS')}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium ${
                summaryMode === 'BUCKETS'
                  ? 'bg-indigo-600 text-white'
                  : 'border border-slate-300 bg-white text-slate-700'
              }`}
            >
              Summary (5 Buckets)
            </button>
            <button
              type="button"
              onClick={() => setSummaryMode('QB51')}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium ${
                summaryMode === 'QB51'
                  ? 'bg-indigo-600 text-white'
                  : 'border border-slate-300 bg-white text-slate-700'
              }`}
            >
              QB Breakdown (51 Accounts)
            </button>
            {summaryMode === 'QB51' && (
              <label className="ml-2 flex items-center gap-1 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={activeOnlyQb}
                  onChange={(e) => setActiveOnlyQb(e.target.checked)}
                />
                <span>Active Only</span>
              </label>
            )}
          </div>
        </div>

        <div className="overflow-x-auto">
          {summaryMode === 'BUCKETS' && metrics ? (
            <table className="w-full text-left text-xs">
              <thead className="bg-slate-50 text-slate-500">
                <tr>
                  <th className="px-3 py-2">Bucket</th>
                  {MONTHS.map((m) => (
                    <th key={m} className="px-2 py-2 text-right">
                      {m}
                    </th>
                  ))}
                  <th className="px-3 py-2 text-right">FY Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {(() => {
                  const resTotalFy = metrics.cogsResourcesLocal.reduce((a, b) => a + b, 0);
                  const resSubRows: [string, number[]][] = [
                    ['↳ Net Salaries (QB 2030)', resourceDetails.netSalary],
                    ['↳ Salaries Tax (QB 2031)', resourceDetails.salaryTax],
                    ['↳ Soc. Ins. Company Share (QB 20321)', resourceDetails.socInsCo],
                    ['↳ Soc. Ins. Employee Share (QB 20322)', resourceDetails.socInsEmp],
                    ['↳ Training & Courses (QB 2010)', resourceDetails.trainingCourses],
                  ];
                  return (
                    <>
                      <tr className="bg-slate-50/70 font-semibold text-slate-900">
                        <td className="px-3 py-2">1. Resources (Staff)</td>
                        {metrics.cogsResourcesLocal.map((v, i) => (
                          <td key={i} className="px-2 py-2 text-right font-mono">
                            {Math.round(v).toLocaleString('en-US')}
                          </td>
                        ))}
                        <td className="px-3 py-2 text-right font-mono">
                          {formatMoney(resTotalFy, workspace.currencyCode, workspace.currencyDecimals)}
                        </td>
                      </tr>
                      {resSubRows.map(([subLabel, subArr]) => (
                        <tr key={subLabel} className="text-slate-600">
                          <td className="py-1.5 pl-6 pr-3">{subLabel}</td>
                          {subArr.map((v, i) => (
                            <td key={i} className="px-2 py-1.5 text-right font-mono">
                              {Math.round(v).toLocaleString('en-US')}
                            </td>
                          ))}
                          <td className="px-3 py-1.5 text-right font-mono">
                            {formatMoney(
                              subArr.reduce((a, b) => a + b, 0),
                              workspace.currencyCode,
                              workspace.currencyDecimals,
                            )}
                          </td>
                        </tr>
                      ))}
                    </>
                  );
                })()}
                {[
                  ['2. Subco', metrics.cogsSubcoLocal],
                  ['3. Materials', metrics.cogsMaterialsLocal],
                  ['4. Other Direct', metrics.cogsOtherLocal],
                  ['5. Misc (36 Blue QB)', metrics.miscLocal],
                ].map(([label, arr]) => {
                  const vals = arr as number[];
                  const fy = vals.reduce((a, b) => a + b, 0);
                  return (
                    <tr key={label as string}>
                      <td className="px-3 py-2 font-medium text-slate-800">{label as string}</td>
                      {vals.map((v, i) => (
                        <td key={i} className="px-2 py-2 text-right font-mono">
                          {Math.round(v).toLocaleString('en-US')}
                        </td>
                      ))}
                      <td className="px-3 py-2 text-right font-mono font-semibold">
                        {formatMoney(fy, workspace.currencyCode, workspace.currencyDecimals)}
                      </td>
                    </tr>
                  );
                })}
                <tr className="bg-indigo-50 font-semibold text-indigo-900">
                  <td className="px-3 py-2">TOTAL DIRECT COGS &amp; MISC</td>
                  {metrics.totalDirectCogsAndMiscLocal.map((v, i) => (
                    <td key={i} className="px-2 py-2 text-right font-mono">
                      {Math.round(v).toLocaleString('en-US')}
                    </td>
                  ))}
                  <td className="px-3 py-2 text-right font-mono">
                    {formatMoney(
                      metrics.totalDirectCogsAndMiscLocal.reduce((a, b) => a + b, 0),
                      workspace.currencyCode,
                      workspace.currencyDecimals,
                    )}
                  </td>
                </tr>
              </tbody>
            </table>
          ) : (
            <table className="w-full text-left text-xs">
              <thead className="bg-slate-50 text-slate-500">
                <tr>
                  <th className="px-3 py-2">QB Account</th>
                  {MONTHS.map((m) => (
                    <th key={m} className="px-2 py-2 text-right">
                      {m}
                    </th>
                  ))}
                  <th className="px-3 py-2 text-right">FY Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {qbEntries.map(([code, arr]) => (
                  <tr key={code}>
                    <td className="px-3 py-1.5 font-mono font-medium">
                      {QB_LABELS[code] ?? code}
                    </td>
                    {arr.map((v, i) => (
                      <td key={i} className="px-2 py-1.5 text-right font-mono">
                        {Math.round(v).toLocaleString('en-US')}
                      </td>
                    ))}
                    <td className="px-3 py-1.5 text-right font-mono font-semibold">
                      {Math.round(arr.reduce((a, b) => a + b, 0)).toLocaleString('en-US')}
                    </td>
                  </tr>
                ))}
                <tr className="bg-indigo-50 font-semibold text-indigo-900">
                  <td className="px-3 py-2">TOTAL QB BREAKDOWN</td>
                  {qbTotalsMonthly.map((v, i) => (
                    <td key={i} className="px-2 py-2 text-right font-mono">
                      {Math.round(v).toLocaleString('en-US')}
                    </td>
                  ))}
                  <td className="px-3 py-2 text-right font-mono">
                    {formatMoney(
                      qbTotalsMonthly.reduce((a, b) => a + b, 0),
                      workspace.currencyCode,
                      workspace.currencyDecimals,
                    )}
                  </td>
                </tr>
              </tbody>
            </table>
          )}
        </div>
      </section>

      {/* Bottom 5 Input Sub-Tabs */}
      <section className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 pb-3">
          <div className="flex flex-wrap gap-1.5">
            {(
              [
                ['RESOURCES', '1. Resources — Staff Plan'],
                ['SUBCO', '2. Subco'],
                ['MATERIAL', '3. Material'],
                ['OTHERS', '4. Others (29-Item Card)'],
                ['MISC', '5. Misc (36 Blue QB)'],
              ] as const
            ).map(([key, label]) => (
              <button
                key={key}
                type="button"
                onClick={() => setSubTab(key)}
                className={`rounded-lg px-3 py-1.5 text-xs font-medium ${
                  subTab === key
                    ? 'bg-indigo-50 text-indigo-700'
                    : 'text-slate-600 hover:bg-slate-100'
                }`}
              >
                {label}
              </button>
            ))}
          </div>

          <DataEntryToolbar
            datasetName={subTab}
            countryCode={workspace.countryCode}
            fiscalYear={workspace.fiscalYear}
            canEdit={canEdit}
            onImported={onReload}
          />
        </div>

        {subTab === 'RESOURCES' && (
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={() => setResFilter('PROJECT')}
                  className={`rounded-md px-2.5 py-1 text-xs font-medium ${
                    resFilter === 'PROJECT'
                      ? 'bg-slate-900 text-white'
                      : 'border border-slate-300 text-slate-700'
                  }`}
                >
                  Project Only
                </button>
                <button
                  type="button"
                  onClick={() => setResFilter('UNASSIGNED')}
                  className={`rounded-md px-2.5 py-1 text-xs font-medium ${
                    resFilter === 'UNASSIGNED'
                      ? 'bg-amber-600 text-white'
                      : 'border border-amber-300 bg-amber-50 text-amber-800'
                  }`}
                >
                  Unassigned from HR ({unassignedCount})
                </button>
                <button
                  type="button"
                  onClick={() => setResFilter('ALL')}
                  className={`rounded-md px-2.5 py-1 text-xs font-medium ${
                    resFilter === 'ALL'
                      ? 'bg-slate-900 text-white'
                      : 'border border-slate-300 text-slate-700'
                  }`}
                >
                  All Country + G&amp;A ({workspace.resourceLines.length})
                </button>
              </div>
              <span className="text-[11px] text-slate-500">
                Allocation is editable here. Salaries &amp; taxes are managed by Country HR (BR-07).
              </span>
            </div>

            <div className="max-h-[55vh] overflow-auto rounded-lg border border-slate-200">
              <table className="w-full text-left text-xs">
                <thead className="sticky top-0 z-10 bg-slate-50 text-slate-500">
                  <tr>
                    <th className="px-3 py-2">Emp ID</th>
                    <th className="px-3 py-2">Name &amp; Position</th>
                    <th className="px-3 py-2">Allocation</th>
                    <th className="px-3 py-2 text-right">Net Salary</th>
                    <th className="px-3 py-2 text-right">Tax + SocIns</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {filteredResources.map((r) => (
                    <tr key={r.id}>
                      <td className="px-3 py-2 font-mono">{r.employeeId}</td>
                      <td className="px-3 py-2">
                        <p className="font-medium text-slate-900">{r.fullName}</p>
                        <p className="text-[11px] text-slate-500">{r.position}</p>
                      </td>
                      <td className="px-3 py-2">
                        <select
                          aria-label={`Assign ${r.fullName}`}
                          disabled={!canEdit}
                          value={
                            r.allocationType === 'PROJECT' && r.projectId
                              ? r.projectId
                              : r.allocationType
                          }
                          onChange={(e) => handleAssignResource(r.id, e.target.value)}
                          className="rounded border border-slate-300 px-2 py-1 text-xs disabled:bg-slate-100"
                        >
                          <option value="UNASSIGNED">UNASSIGNED (Pending)</option>
                          <option value="GA">G&amp;A (Country)</option>
                          {workspace.projects.map((p) => (
                            <option key={p.id} value={p.id}>
                              {p.code} — {p.name}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="px-3 py-2 text-right font-mono">
                        {r.netSalaryLocal.toLocaleString('en-US')}
                      </td>
                      <td className="px-3 py-2 text-right font-mono">
                        {(r.salaryTaxLocal + r.socInsEmpLocal + r.socInsCoLocal).toLocaleString('en-US')}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {subTab === 'SUBCO' && (
          <div className="space-y-3">
            {canEdit && (
              <div className="flex justify-end">
                <button
                  type="button"
                  onClick={() =>
                    onUpdateProjectLine({
                      ...selectedLine,
                      subcoLines: [
                        ...selectedLine.subcoLines,
                        {
                          id: EMPTY_GUID,
                          siteTypeCode: selectedLine.siteTypes[0]?.typeCode ?? 'A',
                          description: '',
                          subcoPct: 0,
                          avgCostLocal: 0,
                          source: 'MANUAL',
                        },
                      ],
                    })
                  }
                  className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-indigo-700"
                >
                  <Plus className="h-3.5 w-3.5" aria-hidden="true" />
                  Add Subco Line
                </button>
              </div>
            )}
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="bg-slate-50 text-slate-500">
                  <tr>
                    <th className="px-3 py-2">Site Type</th>
                    <th className="px-3 py-2">Description</th>
                    <th className="px-3 py-2 text-right">Subco % (0–1)</th>
                    <th className="px-3 py-2 text-right">Avg Cost</th>
                    {canEdit && <th className="px-3 py-2 text-right">Remove</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {selectedLine.subcoLines.map((s, idx) => (
                    <tr key={`${s.id}-${idx}`}>
                      <td className="px-3 py-2">
                        {selectedLine.siteTypes.length > 0 ? (
                          <select
                            aria-label={`Subco Site Type ${idx + 1}`}
                            disabled={!canEdit}
                            value={s.siteTypeCode}
                            onChange={(e) => {
                              const next = [...selectedLine.subcoLines];
                              next[idx] = { ...s, siteTypeCode: e.target.value };
                              onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                            }}
                            className="rounded border border-slate-300 bg-white px-2 py-1 font-mono text-xs disabled:bg-slate-100"
                          >
                            {!selectedLine.siteTypes.some((st) => st.typeCode === s.siteTypeCode) && (
                              <option value={s.siteTypeCode}>{s.siteTypeCode}</option>
                            )}
                            {selectedLine.siteTypes.map((st) => (
                              <option key={st.typeCode} value={st.typeCode}>
                                {st.typeCode} — {st.description}
                              </option>
                            ))}
                          </select>
                        ) : (
                          <input
                            type="text"
                            aria-label={`Subco Site Type ${idx + 1}`}
                            disabled={!canEdit}
                            value={s.siteTypeCode}
                            onChange={(e) => {
                              const next = [...selectedLine.subcoLines];
                              next[idx] = { ...s, siteTypeCode: e.target.value };
                              onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                            }}
                            className="w-16 rounded border border-slate-300 px-2 py-1 font-mono text-xs disabled:bg-slate-100"
                          />
                        )}
                      </td>
                      <td className="px-3 py-2">
                        <input
                          type="text"
                          aria-label={`Subco Description ${idx + 1}`}
                          disabled={!canEdit}
                          value={s.description}
                          onChange={(e) => {
                            const next = [...selectedLine.subcoLines];
                            next[idx] = { ...s, description: e.target.value };
                            onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                          }}
                          placeholder="Description..."
                          className="w-44 rounded border border-slate-300 px-2 py-1 text-xs disabled:bg-slate-100"
                        />
                      </td>
                      <td className="px-3 py-2 text-right">
                        <FormattedNumberInput
                          min={0}
                          max={1}
                          maxDecimals={4}
                          disabled={!canEdit}
                          value={s.subcoPct}
                          onChange={(val) => {
                            const next = [...selectedLine.subcoLines];
                            next[idx] = { ...s, subcoPct: val };
                            onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                          }}
                          className="w-20 rounded border border-slate-300 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-3 py-2 text-right">
                        <FormattedNumberInput
                          min={0}
                          maxDecimals={2}
                          disabled={!canEdit}
                          value={s.avgCostLocal}
                          onChange={(val) => {
                            const next = [...selectedLine.subcoLines];
                            next[idx] = { ...s, avgCostLocal: val };
                            onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                          }}
                          className="w-28 rounded border border-slate-300 px-2 py-1 text-right"
                        />
                      </td>
                      {canEdit && (
                        <td className="px-3 py-2 text-right">
                          <button
                            type="button"
                            aria-label={`Remove Subco ${idx + 1}`}
                            onClick={() => {
                              const next = selectedLine.subcoLines.filter((_, i) => i !== idx);
                              onUpdateProjectLine({ ...selectedLine, subcoLines: next });
                            }}
                            className="rounded p-1 text-rose-600 hover:bg-rose-50"
                          >
                            <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                          </button>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {subTab === 'MATERIAL' && (
          <div className="space-y-3">
            {canEdit && (
              <div className="flex justify-end">
                <button
                  type="button"
                  onClick={() =>
                    onUpdateProjectLine({
                      ...selectedLine,
                      materialLines: [
                        ...selectedLine.materialLines,
                        {
                          id: EMPTY_GUID,
                          siteTypeCode: selectedLine.siteTypes[0]?.typeCode ?? 'A',
                          itemDescription: '',
                          unitsPerSite: 0,
                          unitCostLocal: 0,
                          source: 'MANUAL',
                        },
                      ],
                    })
                  }
                  className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-indigo-700"
                >
                  <Plus className="h-3.5 w-3.5" aria-hidden="true" />
                  Add Material Line
                </button>
              </div>
            )}
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="bg-slate-50 text-slate-500">
                  <tr>
                    <th className="px-3 py-2">Site Type</th>
                    <th className="px-3 py-2">Item</th>
                    <th className="px-3 py-2 text-right">Units/Site</th>
                    <th className="px-3 py-2 text-right">Unit Cost</th>
                    {canEdit && <th className="px-3 py-2 text-right">Remove</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {selectedLine.materialLines.map((m, idx) => (
                    <tr key={`${m.id}-${idx}`}>
                      <td className="px-3 py-2">
                        {selectedLine.siteTypes.length > 0 ? (
                          <select
                            aria-label={`Material Site Type ${idx + 1}`}
                            disabled={!canEdit}
                            value={m.siteTypeCode}
                            onChange={(e) => {
                              const next = [...selectedLine.materialLines];
                              next[idx] = { ...m, siteTypeCode: e.target.value };
                              onUpdateProjectLine({ ...selectedLine, materialLines: next });
                            }}
                            className="rounded border border-slate-300 bg-white px-2 py-1 font-mono text-xs disabled:bg-slate-100"
                          >
                            {!selectedLine.siteTypes.some((st) => st.typeCode === m.siteTypeCode) && (
                              <option value={m.siteTypeCode}>{m.siteTypeCode}</option>
                            )}
                            {selectedLine.siteTypes.map((st) => (
                              <option key={st.typeCode} value={st.typeCode}>
                                {st.typeCode} — {st.description}
                              </option>
                            ))}
                          </select>
                        ) : (
                          <input
                            type="text"
                            aria-label={`Material Site Type ${idx + 1}`}
                            disabled={!canEdit}
                            value={m.siteTypeCode}
                            onChange={(e) => {
                              const next = [...selectedLine.materialLines];
                              next[idx] = { ...m, siteTypeCode: e.target.value };
                              onUpdateProjectLine({ ...selectedLine, materialLines: next });
                            }}
                            className="w-16 rounded border border-slate-300 px-2 py-1 font-mono text-xs disabled:bg-slate-100"
                          />
                        )}
                      </td>
                      <td className="px-3 py-2">
                        <input
                          type="text"
                          aria-label={`Material Item ${idx + 1}`}
                          disabled={!canEdit}
                          value={m.itemDescription}
                          onChange={(e) => {
                            const next = [...selectedLine.materialLines];
                            next[idx] = { ...m, itemDescription: e.target.value };
                            onUpdateProjectLine({ ...selectedLine, materialLines: next });
                          }}
                          placeholder="Material item..."
                          className="w-48 rounded border border-slate-300 px-2 py-1 text-xs disabled:bg-slate-100"
                        />
                      </td>
                      <td className="px-3 py-2 text-right">
                        <FormattedNumberInput
                          min={0}
                          maxDecimals={6}
                          disabled={!canEdit}
                          value={m.unitsPerSite}
                          onChange={(val) => {
                            const next = [...selectedLine.materialLines];
                            next[idx] = { ...m, unitsPerSite: val };
                            onUpdateProjectLine({ ...selectedLine, materialLines: next });
                          }}
                          className="w-24 rounded border border-slate-300 px-2 py-1 text-right"
                        />
                      </td>
                      <td className="px-3 py-2 text-right">
                        <FormattedNumberInput
                          min={0}
                          maxDecimals={2}
                          disabled={!canEdit}
                          value={m.unitCostLocal}
                          onChange={(val) => {
                            const next = [...selectedLine.materialLines];
                            next[idx] = { ...m, unitCostLocal: val };
                            onUpdateProjectLine({ ...selectedLine, materialLines: next });
                          }}
                          className="w-28 rounded border border-slate-300 px-2 py-1 text-right"
                        />
                      </td>
                      {canEdit && (
                        <td className="px-3 py-2 text-right">
                          <button
                            type="button"
                            aria-label={`Remove Material ${idx + 1}`}
                            onClick={() => {
                              const next = selectedLine.materialLines.filter((_, i) => i !== idx);
                              onUpdateProjectLine({ ...selectedLine, materialLines: next });
                            }}
                            className="rounded p-1 text-rose-600 hover:bg-rose-50"
                          >
                            <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                          </button>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {subTab === 'OTHERS' && (
          <div className="max-h-[60vh] overflow-auto rounded-lg border border-slate-200">
            <table className="w-full border-separate border-spacing-0 text-left text-xs">
              <thead className="sticky top-0 z-20 bg-slate-50 text-slate-500">
                <tr>
                  <th className="sticky left-0 z-30 min-w-[180px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                    Category / Type
                  </th>
                  <th className="sticky left-[180px] z-30 min-w-[65px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                    QB
                  </th>
                  <th className="sticky left-[245px] z-30 min-w-[105px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2 text-right">
                    Rate
                  </th>
                  {MONTHS.map((m) => (
                    <th key={m} className="border-b border-slate-200 bg-slate-50 px-1.5 py-2 text-right">
                      {m} Qty
                    </th>
                  ))}
                  <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                    FY Qty
                  </th>
                  <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                    FY Cost
                  </th>
                </tr>
              </thead>
              <tbody>
                {selectedLine.cogsOtherDetails.map((d, idx) => {
                  const fyQty = d.monthlyQty.reduce((a, b) => a + b, 0);
                  const fyCost = fyQty * d.unitRateLocal;
                  return (
                    <tr key={d.id} className={d.isUsed ? 'bg-indigo-50/20' : ''}>
                      <td className="sticky left-0 z-10 border-b border-slate-100 bg-white px-2 py-1.5">
                        <span className="font-medium text-slate-900">
                          {d.category} — {d.itemType}
                        </span>
                      </td>
                      <td className="sticky left-[180px] z-10 border-b border-slate-100 bg-white px-2 py-1.5 font-mono">
                        {d.qbAccountCode}
                      </td>
                      <td className="sticky left-[245px] z-10 border-b border-r-2 border-slate-200 bg-white px-2 py-1 text-right">
                        <FormattedNumberInput
                          aria-label={`${d.category} ${d.itemType} Rate`}
                          min={0}
                          maxDecimals={2}
                          disabled={!canEdit}
                          value={d.unitRateLocal}
                          onChange={(val) => {
                            const next = [...selectedLine.cogsOtherDetails];
                            next[idx] = { ...d, unitRateLocal: val };
                            onUpdateProjectLine({ ...selectedLine, cogsOtherDetails: next });
                          }}
                          className="w-24 rounded border border-slate-300 px-1.5 py-0.5 text-right"
                        />
                      </td>
                      {MONTHS.map((mLabel, mIdx) => (
                        <td key={mLabel} className="border-b border-slate-100 px-1 py-1 text-right">
                          <FormattedNumberInput
                            aria-label={`${d.category} ${d.itemType} ${mLabel}`}
                            min={0}
                            maxDecimals={2}
                            disabled={!canEdit}
                            value={d.monthlyQty[mIdx] ?? 0}
                            onChange={(val) => {
                              const nextQty = [...d.monthlyQty];
                              nextQty[mIdx] = val;
                              const anyUsed = nextQty.some((q) => q > 0);
                              const next = [...selectedLine.cogsOtherDetails];
                              next[idx] = { ...d, monthlyQty: nextQty, isUsed: anyUsed };
                              onUpdateProjectLine({ ...selectedLine, cogsOtherDetails: next });
                            }}
                            className="w-16 rounded border border-slate-300 px-1.5 py-0.5 text-right"
                          />
                        </td>
                      ))}
                      <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono">
                        {fyQty.toLocaleString('en-US')}
                      </td>
                      <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold text-slate-900">
                        {fyCost.toLocaleString('en-US')}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {subTab === 'MISC' && (
          <div className="space-y-3">
            {canEdit && (
              <div className="flex justify-end">
                <button
                  type="button"
                  onClick={() =>
                    onUpdateProjectLine({
                      ...selectedLine,
                      miscLines: [
                        ...selectedLine.miscLines,
                        {
                          id: EMPTY_GUID,
                          description: '',
                          qbAccountCode: '2041',
                          monthlyAmountLocal: Array(12).fill(0),
                          source: 'MANUAL',
                        },
                      ],
                    })
                  }
                  className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-indigo-700"
                >
                  <Plus className="h-3.5 w-3.5" aria-hidden="true" />
                  Add Misc Line
                </button>
              </div>
            )}
            <div className="max-h-[55vh] overflow-auto rounded-lg border border-slate-200">
              <table className="w-full border-separate border-spacing-0 text-left text-xs">
                <thead className="sticky top-0 z-20 bg-slate-50 text-slate-500">
                  <tr>
                    <th className="sticky left-0 z-30 min-w-[170px] border-b border-slate-200 bg-slate-50 px-2 py-2">
                      Description
                    </th>
                    <th className="sticky left-[170px] z-30 min-w-[180px] border-b border-r-2 border-slate-200 bg-slate-50 px-2 py-2">
                      QB Account
                    </th>
                    {MONTHS.map((m) => (
                      <th key={m} className="border-b border-slate-200 bg-slate-50 px-1.5 py-2 text-right">
                        {m}
                      </th>
                    ))}
                    <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                      FY Amount
                    </th>
                    {canEdit && (
                      <th className="border-b border-slate-200 bg-slate-50 px-2 py-2 text-right">
                        Remove
                      </th>
                    )}
                  </tr>
                </thead>
                <tbody>
                  {selectedLine.miscLines.map((m, idx) => (
                    <tr key={`${m.id}-${idx}`}>
                      <td className="sticky left-0 z-10 border-b border-slate-100 bg-white px-2 py-1">
                        <input
                          type="text"
                          aria-label={`Misc Description ${idx + 1}`}
                          disabled={!canEdit}
                          value={m.description}
                          onChange={(e) => {
                            const next = [...selectedLine.miscLines];
                            next[idx] = { ...m, description: e.target.value };
                            onUpdateProjectLine({ ...selectedLine, miscLines: next });
                          }}
                          placeholder="Expense description..."
                          className="w-40 rounded border border-slate-300 px-2 py-1 text-xs disabled:bg-slate-100"
                        />
                      </td>
                      <td className="sticky left-[170px] z-10 border-b border-r-2 border-slate-200 bg-white px-2 py-1">
                        <select
                          aria-label={`Misc QB ${idx + 1}`}
                          disabled={!canEdit}
                          value={m.qbAccountCode}
                          onChange={(e) => {
                            const next = [...selectedLine.miscLines];
                            next[idx] = { ...m, qbAccountCode: e.target.value };
                            onUpdateProjectLine({ ...selectedLine, miscLines: next });
                          }}
                          className="w-44 rounded border border-slate-300 bg-white px-2 py-1 text-xs disabled:bg-slate-100"
                        >
                          {!ALLOWED_MISC_QB_CODES.some((q) => q.code === m.qbAccountCode) && (
                            <option value={m.qbAccountCode}>{m.qbAccountCode}</option>
                          )}
                          {ALLOWED_MISC_QB_CODES.map((q) => (
                            <option key={q.code} value={q.code}>
                              {q.label}
                            </option>
                          ))}
                        </select>
                      </td>
                      {MONTHS.map((mLabel, mIdx) => (
                        <td key={mLabel} className="border-b border-slate-100 px-1 py-1 text-right">
                          <FormattedNumberInput
                            aria-label={`Misc ${idx + 1} ${mLabel}`}
                            min={0}
                            maxDecimals={2}
                            disabled={!canEdit}
                            value={m.monthlyAmountLocal[mIdx] ?? 0}
                            onChange={(val) => {
                              const nextAmts = [...m.monthlyAmountLocal];
                              nextAmts[mIdx] = val;
                              const next = [...selectedLine.miscLines];
                              next[idx] = { ...m, monthlyAmountLocal: nextAmts };
                              onUpdateProjectLine({ ...selectedLine, miscLines: next });
                            }}
                            className="w-24 rounded border border-slate-300 px-1.5 py-0.5 text-right"
                          />
                        </td>
                      ))}
                      <td className="border-b border-slate-100 px-2 py-1.5 text-right font-mono font-semibold text-slate-900">
                        {m.monthlyAmountLocal.reduce((a, b) => a + b, 0).toLocaleString('en-US')}
                      </td>
                      {canEdit && (
                        <td className="border-b border-slate-100 px-2 py-1 text-right">
                          <button
                            type="button"
                            aria-label={`Remove Misc ${idx + 1}`}
                            onClick={() => {
                              const next = selectedLine.miscLines.filter((_, i) => i !== idx);
                              onUpdateProjectLine({ ...selectedLine, miscLines: next });
                            }}
                            className="rounded p-1 text-rose-600 hover:bg-rose-50"
                          >
                            <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                          </button>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </section>
    </div>
  );
}
