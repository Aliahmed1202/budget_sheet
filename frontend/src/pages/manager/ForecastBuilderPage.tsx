import { useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Eye, Save, Send, UserCheck } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { apiRequest, ApiError } from '../../lib/apiClient';
import { compareProjectCodeAsc, type ForecastWorkspaceDto } from '../../types/forecast';
import {
  AddGaLineModal,
  AddProjectModal,
  AddSiteTypeModal,
  SubmitForecastModal,
} from './ForecastModals';
import { CogsOpexTab } from './tabs/CogsOpexTab';
import { PnlReportTab } from './tabs/PnlReportTab';
import { ReceivablesPayablesTab } from './tabs/ReceivablesPayablesTab';
import {
  CashFlowTab,
  CountryGaTab,
  GrossProfitTab,
  MilestonesInvoicingTab,
  ProjectsListTab,
  SalesSiteTypesTab,
} from './tabs/ForecastTabs';

type TabKey = 'PROJECTS' | 'SALES' | 'COGS' | 'GP' | 'MILESTONES' | 'GA' | 'CASHFLOW' | 'PNL' | 'RP';

export function ForecastBuilderPage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const isHighBoard = user?.role === 'HIGH_BOARD';

  const [selectedCountry, setSelectedCountry] = useState(
    searchParams.get('country')?.toUpperCase() || user?.countryCode || 'BJ',
  );
  const countryCode = isHighBoard ? selectedCountry : (user?.countryCode ?? 'BJ');

  const [fiscalYear, setFiscalYear] = useState(Number(searchParams.get('year')) || 2026);
  const [activeTab, setActiveTab] = useState<TabKey>('PROJECTS');
  const [selectedProjectId, setSelectedProjectId] = useState<string>('');
  const [draft, setDraft] = useState<ForecastWorkspaceDto | null>(null);
  const [isDirty, setIsDirty] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const [showAddProject, setShowAddProject] = useState(false);
  const [showAddSiteType, setShowAddSiteType] = useState(false);
  const [showAddGa, setShowAddGa] = useState(false);
  const [showSubmitConfirm, setShowSubmitConfirm] = useState(false);
  const [returnComment, setReturnComment] = useState('');

  const { data: countries = [] } = useQuery({
    queryKey: ['ref-countries'],
    queryFn: () => apiRequest<{ countryCode: string; name: string }[]>('/api/v1/reference/countries'),
    enabled: isHighBoard,
  });

  const workspaceQuery = useQuery({
    queryKey: ['forecast', countryCode, fiscalYear],
    queryFn: () =>
      apiRequest<ForecastWorkspaceDto>(`/api/v1/forecasts/${countryCode}/${fiscalYear}`),
  });

  useEffect(() => {
    if (workspaceQuery.data) {
      const sortedProjects = [...workspaceQuery.data.projects].sort((a, b) =>
        compareProjectCodeAsc(a.code, b.code),
      );
      setDraft({ ...workspaceQuery.data, projects: sortedProjects });
      setIsDirty(false);
      if (!selectedProjectId && sortedProjects.length > 0) {
        setSelectedProjectId(sortedProjects[0].id);
      }
    }
  }, [workspaceQuery.data, selectedProjectId]);

  const reloadWorkspace = async () => {
    await queryClient.invalidateQueries({ queryKey: ['forecast', countryCode, fiscalYear] });
  };

  if (workspaceQuery.isLoading || !draft) {
    return (
      <div className="rounded-xl border border-slate-200 bg-white p-8 text-center text-sm text-slate-500">
        Loading {countryCode} {fiscalYear} Annual Forecast Builder...
      </div>
    );
  }

  if (user?.role === 'COUNTRY_FINANCE' && draft.assignedPreparerRole !== 'COUNTRY_FINANCE') {
    return (
      <div className="rounded-xl border border-amber-200 bg-amber-50 p-8 text-center shadow-sm">
        <h1 className="text-lg font-semibold text-amber-950">
          Forecast Builder Access Restricted
        </h1>
        <p className="mt-2 text-sm text-amber-900">
          The Annual Forecast Builder for <strong>{draft.countryName}</strong> (FY{' '}
          {draft.fiscalYear}) is hidden for Country Finance until a System Administrator (or
          Country Manager) assigns it to Country Finance.
        </p>
        <div className="mt-4">
          <Link
            to="/finance"
            className="inline-flex items-center rounded-lg bg-indigo-600 px-4 py-2 text-xs font-medium text-white hover:bg-indigo-700"
          >
            Back to Monthly Close
          </Link>
        </div>
      </div>
    );
  }

  const isEditableStatus = draft.status === 'DRAFT' || draft.status === 'RETURNED';
  const canEdit = isEditableStatus && user?.role === draft.assignedPreparerRole;

  const selectedProject = draft.projects.find((p) => p.id === selectedProjectId) ?? draft.projects[0];
  const selectedLine = selectedProject
    ? draft.projectLines.find((pl) => pl.projectId === selectedProject.id)
    : undefined;

  // BR-10: Check milestone 100% rule across all projects
  const offendingMilestones = draft.projectLines
    .filter((pl) => {
      const sum = pl.milestones.reduce((acc, m) => acc + m.billingPct, 0);
      return Math.abs(sum - 1) > 0.0001;
    })
    .map((pl) => {
      const p = draft.projects.find((x) => x.id === pl.projectId);
      const sum = pl.milestones.reduce((acc, m) => acc + m.billingPct, 0);
      return `${p?.code ?? pl.projectId} (${(sum * 100).toFixed(1)}%)`;
    });

  const hasMilestoneErrors = offendingMilestones.length > 0;

  const handleSaveDraft = async () => {
    setErrorMsg(null);
    setToast(null);
    setSaving(true);
    try {
      const updated = await apiRequest<ForecastWorkspaceDto>(
        `/api/v1/forecasts/${draft.id}/draft`,
        {
          method: 'PUT',
          body: JSON.stringify({
            rowVersionBase64: draft.rowVersionBase64,
            projectLines: draft.projectLines,
            resourceAllocations: draft.resourceLines.map((r) => ({
              resourceId: r.id,
              allocationType: r.allocationType,
              projectId: r.projectId,
            })),
            gaLines: draft.gaLines,
            cashFlowInput: draft.cashFlowInput,
            otherRevenue: draft.otherRevenue ?? {
              salesLocal: new Array(12).fill(0),
              cogsLocal: new Array(12).fill(0),
            },
            otherExpensesLocal: draft.otherExpensesLocal ?? new Array(12).fill(0),
            otherExpensesBreakdown: draft.otherExpensesBreakdown ?? {
              depreciationExpensesLocal: draft.otherExpensesLocal ?? new Array(12).fill(0),
              exchangeGainLossLocal: new Array(12).fill(0),
              interestExpenseLocal: new Array(12).fill(0),
            },
          }),
        },
      );
      setDraft(updated);
      setIsDirty(false);
      setToast('Draft saved and recalculated on server.');
      await reloadWorkspace();
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Failed to save draft.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelegate = async (targetRole: 'COUNTRY_FINANCE' | 'COUNTRY_MANAGER') => {
    setErrorMsg(null);
    try {
      const updated = await apiRequest<ForecastWorkspaceDto>(
        `/api/v1/forecasts/${draft.id}/delegate`,
        {
          method: 'POST',
          body: JSON.stringify({ targetRole }),
        },
      );
      setDraft(updated);
      setToast(`Forecast preparer assigned to ${targetRole}.`);
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Delegation failed.');
    }
  };

  const handleRequestFinanceAccess = async () => {
    setErrorMsg(null);
    try {
      const updated = await apiRequest<ForecastWorkspaceDto>(
        `/api/v1/forecasts/${draft.id}/finance-request`,
        {
          method: 'POST',
          body: JSON.stringify({ note: 'Requesting access to prepare Annual Plan.' }),
        },
      );
      setDraft(updated);
      setToast('Delegation request sent to Country Manager.');
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Request failed.');
    }
  };

  const handleManagerReview = async (approve: boolean) => {
    setErrorMsg(null);
    try {
      const updated = await apiRequest<ForecastWorkspaceDto>(
        `/api/v1/forecasts/${draft.id}/manager-review`,
        {
          method: 'POST',
          body: JSON.stringify({ approve, comments: returnComment }),
        },
      );
      setDraft(updated);
      setToast(approve ? 'Forwarded to High Board.' : 'Returned to Country Finance.');
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Review failed.');
    }
  };

  return (
    <div className="space-y-5">
      <header className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
        <div>
          <div className="flex items-center gap-2.5">
            <h1 className="text-xl font-semibold text-slate-900">
              Annual Forecast Builder — {draft.countryName} ({draft.fiscalYear})
            </h1>
            <span
              className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ring-1 ${draft.status === 'APPROVED_LOCKED'
                  ? 'bg-emerald-50 text-emerald-700 ring-emerald-200'
                  : draft.status === 'SUBMITTED'
                    ? 'bg-indigo-50 text-indigo-700 ring-indigo-200'
                    : draft.status === 'PENDING_MANAGER_APPROVAL'
                      ? 'bg-sky-50 text-sky-700 ring-sky-200'
                      : draft.status === 'RETURNED'
                        ? 'bg-rose-50 text-rose-700 ring-rose-200'
                        : 'bg-amber-50 text-amber-800 ring-amber-200'
                }`}
            >
              {draft.status} &bull; v{draft.version}
            </span>
          </div>
          <p className="mt-0.5 text-xs text-slate-500">
            Active Preparer: <strong>{draft.assignedPreparerRole}</strong>
            {!canEdit && ' (Read-Only for your role/state)'}
            {isDirty && ' • Unsaved changes'}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {isHighBoard && (
            <select
              id="fb-country"
              aria-label="Country Scope"
              value={selectedCountry}
              onChange={(e) => {
                setSelectedCountry(e.target.value);
                setSelectedProjectId('');
              }}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-800"
            >
              {countries.length === 0 ? (
                <option value={selectedCountry}>{selectedCountry}</option>
              ) : (
                countries.map((c) => (
                  <option key={c.countryCode} value={c.countryCode}>
                    {c.name} ({c.countryCode})
                  </option>
                ))
              )}
            </select>
          )}

          <select
            aria-label="Fiscal Year"
            value={fiscalYear}
            onChange={(e) => setFiscalYear(Number(e.target.value))}
            className="rounded-lg border border-slate-300 px-3 py-1.5 text-xs"
          >
            <option value={2026}>FY 2026</option>
            <option value={2027}>FY 2027</option>
          </select>

          {user?.role === 'COUNTRY_MANAGER' && isEditableStatus && (
            <button
              type="button"
              onClick={() =>
                void handleDelegate(
                  draft.assignedPreparerRole === 'COUNTRY_MANAGER'
                    ? 'COUNTRY_FINANCE'
                    : 'COUNTRY_MANAGER',
                )
              }
              className="inline-flex items-center gap-1 rounded-lg border border-slate-300 px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50"
            >
              <UserCheck className="h-3.5 w-3.5" aria-hidden="true" />
              <span>
                {draft.assignedPreparerRole === 'COUNTRY_MANAGER'
                  ? 'Assign to Country Finance'
                  : 'Reclaim Ownership'}
              </span>
            </button>
          )}

          {user?.role === 'COUNTRY_FINANCE' &&
            isEditableStatus &&
            draft.assignedPreparerRole === 'COUNTRY_MANAGER' && (
              <button
                type="button"
                onClick={() => void handleRequestFinanceAccess()}
                className="rounded-lg border border-indigo-300 bg-indigo-50 px-3 py-1.5 text-xs font-medium text-indigo-700"
              >
                Request to Fill Annual Plan
              </button>
            )}

          {canEdit && (
            <>
              <button
                type="button"
                disabled={saving || hasMilestoneErrors}
                onClick={() => void handleSaveDraft()}
                className="inline-flex items-center gap-1 rounded-lg border border-slate-300 bg-white px-3.5 py-1.5 text-xs font-medium text-slate-800 hover:bg-slate-50 disabled:opacity-40"
              >
                <Save className="h-3.5 w-3.5" aria-hidden="true" />
                <span>{saving ? 'Saving...' : 'Save Draft'}</span>
              </button>

              <button
                type="button"
                disabled={hasMilestoneErrors}
                onClick={() => setShowSubmitConfirm(true)}
                className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3.5 py-1.5 text-xs font-medium text-white hover:bg-indigo-700 disabled:opacity-40"
              >
                <Send className="h-3.5 w-3.5" aria-hidden="true" />
                <span>
                  {user?.role === 'COUNTRY_FINANCE'
                    ? 'Submit to Country Manager'
                    : 'Submit to High Board'}
                </span>
              </button>
            </>
          )}
        </div>
      </header>

      {isHighBoard && (
        <div
          role="status"
          className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-indigo-200 bg-indigo-50/80 p-3.5 text-xs text-indigo-950"
        >
          <div className="flex items-center gap-2">
            <Eye className="h-4 w-4 shrink-0 text-indigo-600" aria-hidden="true" />
            <span>
              <strong>High Board Live Oversight (Read-Only):</strong> Viewing live{' '}
              <strong>{draft.countryName}</strong> FY {draft.fiscalYear} forecast progress (status:{' '}
              <strong>{draft.status}</strong>, preparer: <strong>{draft.assignedPreparerRole}</strong>
              ) — visible even before formal submission.
            </span>
          </div>
          {draft.status === 'SUBMITTED' && (
            <Link
              to="/board/approvals"
              className="rounded-lg bg-indigo-600 px-3 py-1 font-medium text-white hover:bg-indigo-700"
            >
              Review in Approvals Queue
            </Link>
          )}
        </div>
      )}

      {user?.role === 'COUNTRY_MANAGER' && draft.status === 'PENDING_MANAGER_APPROVAL' && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-200 bg-amber-50 p-4 text-xs text-amber-900">
          <span className="font-medium">
            Country Finance submitted this plan for your approval (BR-03).
          </span>
          <div className="flex flex-wrap items-center gap-2">
            <input
              type="text"
              placeholder="Comments (required if returning)"
              value={returnComment}
              onChange={(e) => setReturnComment(e.target.value)}
              className="rounded border border-amber-300 bg-white px-2.5 py-1 text-xs"
            />
            <button
              type="button"
              onClick={() => void handleManagerReview(false)}
              className="rounded-lg border border-rose-300 bg-white px-3 py-1.5 font-medium text-rose-700"
            >
              Return to Finance
            </button>
            <button
              type="button"
              onClick={() => void handleManagerReview(true)}
              className="rounded-lg bg-emerald-600 px-3 py-1.5 font-medium text-white"
            >
              Approve &amp; Forward to High Board
            </button>
          </div>
        </div>
      )}

      {hasMilestoneErrors && (
        <div
          role="alert"
          className="flex items-start gap-2 rounded-xl border border-rose-200 bg-rose-50 p-3.5 text-xs text-rose-800"
        >
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
          <span>
            <strong>BR-10 Validation Blocked:</strong> Every project&apos;s milestones must sum to
            100% before saving or submitting. Offending: {offendingMilestones.join(', ')}
          </span>
        </div>
      )}

      {errorMsg && (
        <p role="alert" className="rounded-lg bg-rose-50 p-3 text-xs text-rose-700">
          {errorMsg}
        </p>
      )}
      {toast && (
        <p role="status" className="rounded-lg bg-emerald-50 p-3 text-xs text-emerald-700">
          {toast}
        </p>
      )}

      {/* 9-Tab Segmented Strip + Active Project Selector */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div
          role="tablist"
          aria-label="Forecast Builder Tabs"
          className="flex flex-wrap gap-1 rounded-xl border border-slate-200/80 bg-slate-100/90 p-1.5"
        >
          {(
            [
              ['PROJECTS', `1. Projects List (${draft.projects.length})`],
              ['SALES', '2. Sales & Site Types'],
              ['COGS', '3. COGS & Other OpEx'],
              ['GP', '4. Gross Profit'],
              ['MILESTONES', '5. Milestones & Accrued'],
              ['GA', `6. Country G&A (${draft.gaLines.length})`],
              ['CASHFLOW', '7. Cash Flow Inputs'],
              ['PNL', '8. P&L Report'],
              ['RP', '9. R & P'],
            ] as const
          ).map(([key, label]) => (
            <button
              key={key}
              type="button"
              role="tab"
              aria-selected={activeTab === key}
              onClick={() => setActiveTab(key)}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-all ${activeTab === key
                  ? 'bg-white text-indigo-700 shadow-sm ring-1 ring-slate-200/80'
                  : 'text-slate-600 hover:bg-white/60 hover:text-slate-900'
                }`}
            >
              {label}
            </button>
          ))}
        </div>

        {(activeTab === 'SALES' ||
          activeTab === 'COGS' ||
          activeTab === 'GP' ||
          activeTab === 'MILESTONES') && (
            <select
              aria-label="Active Project"
              value={selectedProject?.id ?? ''}
              onChange={(e) => setSelectedProjectId(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium"
            >
              {draft.projects.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.code} — {p.name}
                </option>
              ))}
            </select>
          )}
      </div>

      {activeTab === 'PROJECTS' && (
        <ProjectsListTab
          workspace={draft}
          canEdit={canEdit}
          onOpenAddProject={() => setShowAddProject(true)}
          onReload={() => void reloadWorkspace()}
        />
      )}

      {activeTab === 'SALES' && (
        <SalesSiteTypesTab
          workspace={draft}
          selectedLine={selectedLine}
          canEdit={canEdit}
          onUpdateLine={(nextLine) => {
            setDraft({
              ...draft,
              projectLines: draft.projectLines.map((pl) =>
                pl.id === nextLine.id ? nextLine : pl,
              ),
            });
            setIsDirty(true);
          }}
          onOpenAddSiteType={() => setShowAddSiteType(true)}
          onReload={() => void reloadWorkspace()}
        />
      )}

      {activeTab === 'COGS' && (
        <CogsOpexTab
          workspace={draft}
          selectedProject={selectedProject}
          selectedLine={selectedLine}
          canEdit={canEdit}
          onUpdateResources={(nextRes) => {
            setDraft({ ...draft, resourceLines: nextRes });
            setIsDirty(true);
          }}
          onUpdateProjectLine={(nextLine) => {
            setDraft({
              ...draft,
              projectLines: draft.projectLines.map((pl) =>
                pl.id === nextLine.id ? nextLine : pl,
              ),
            });
            setIsDirty(true);
          }}
          onReload={() => void reloadWorkspace()}
        />
      )}

      {activeTab === 'GP' && (
        <GrossProfitTab
          workspace={draft}
          selectedProject={selectedProject}
          onSelectProject={(pid) => setSelectedProjectId(pid)}
        />
      )}

      {activeTab === 'MILESTONES' && (
        <MilestonesInvoicingTab
          workspace={draft}
          selectedLine={selectedLine}
          canEdit={canEdit}
          onUpdateLine={(nextLine) => {
            setDraft({
              ...draft,
              projectLines: draft.projectLines.map((pl) =>
                pl.id === nextLine.id ? nextLine : pl,
              ),
            });
            setIsDirty(true);
          }}
        />
      )}

      {activeTab === 'GA' && (
        <CountryGaTab
          workspace={draft}
          gaLines={draft.gaLines}
          canEdit={canEdit}
          onUpdateGaLines={(nextGa) => {
            setDraft({ ...draft, gaLines: nextGa });
            setIsDirty(true);
          }}
          onOpenAddGa={() => setShowAddGa(true)}
          onReload={() => void reloadWorkspace()}
        />
      )}

      {activeTab === 'CASHFLOW' && (
        <CashFlowTab
          workspace={draft}
          cashFlowInput={draft.cashFlowInput}
          canEdit={canEdit}
          onUpdateCashFlow={(nextCf) => {
            setDraft({ ...draft, cashFlowInput: nextCf });
            setIsDirty(true);
          }}
        />
      )}

      {activeTab === 'PNL' && (
        <PnlReportTab
          workspace={draft}
          canEdit={canEdit}
          onChangeOtherRevenue={(next) => {
            setDraft((prev) => (prev ? { ...prev, otherRevenue: next } : prev));
            setIsDirty(true);
          }}
          onChangeOtherExpensesBreakdown={(next) => {
            const totals = next.depreciationExpensesLocal.map(
              (d, i) =>
                d + (next.exchangeGainLossLocal[i] ?? 0) + (next.interestExpenseLocal[i] ?? 0),
            );
            setDraft((prev) =>
              prev
                ? { ...prev, otherExpensesBreakdown: next, otherExpensesLocal: totals }
                : prev,
            );
            setIsDirty(true);
          }}
        />
      )}

      {activeTab === 'RP' && <ReceivablesPayablesTab workspace={draft} />}

      {showAddProject && (
        <AddProjectModal
          onClose={() => setShowAddProject(false)}
          onSubmit={async (payload) => {
            const updated = await apiRequest<ForecastWorkspaceDto>(
              `/api/v1/forecasts/${draft.id}/projects`,
              { method: 'POST', body: JSON.stringify(payload) },
            );
            setDraft(updated);
            setToast('Project added to forecast.');
          }}
        />
      )}

      {showAddSiteType && selectedLine && (
        <AddSiteTypeModal
          onClose={() => setShowAddSiteType(false)}
          onAdd={(typeCode, description, unitPriceLocal) => {
            const nextLine = {
              ...selectedLine,
              siteTypes: [
                ...selectedLine.siteTypes,
                {
                  id: '00000000-0000-0000-0000-000000000000',
                  typeCode,
                  description,
                  unitPriceLocal,
                  monthlyQty: Array(12).fill(0),
                  source: 'MANUAL' as const,
                },
              ],
            };
            setDraft({
              ...draft,
              projectLines: draft.projectLines.map((pl) =>
                pl.id === nextLine.id ? nextLine : pl,
              ),
            });
            setIsDirty(true);
          }}
        />
      )}

      {showAddGa && (
        <AddGaLineModal
          onClose={() => setShowAddGa(false)}
          onAdd={(department, category, qbAccountCode, monthlyAmount) => {
            setDraft({
              ...draft,
              gaLines: [
                ...draft.gaLines,
                {
                  id: '00000000-0000-0000-0000-000000000000',
                  department,
                  category,
                  qbAccountCode,
                  monthlyAmountLocal: Array(12).fill(monthlyAmount),
                  source: 'MANUAL',
                },
              ],
            });
            setIsDirty(true);
          }}
        />
      )}

      {showSubmitConfirm && (
        <SubmitForecastModal
          targetLabel={user?.role === 'COUNTRY_FINANCE' ? 'Country Manager' : 'High Board'}
          onClose={() => setShowSubmitConfirm(false)}
          onConfirm={async () => {
            const updated = await apiRequest<ForecastWorkspaceDto>(
              `/api/v1/forecasts/${draft.id}/submit`,
              { method: 'POST' },
            );
            setDraft(updated);
            setToast('Forecast submitted.');
          }}
        />
      )}
    </div>
  );
}
