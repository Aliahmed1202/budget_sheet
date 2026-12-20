import { Download, Plus, RefreshCw, Upload, X } from 'lucide-react';
import { useState } from 'react';
import { apiRequest, ApiError, getAccessToken } from '../../lib/apiClient';

interface DryRunResult {
  batchId: string;
  totalRows: number;
  validRows: number;
  warningRows: number;
  errorRows: number;
  isDuplicateFile: boolean;
  errors: { rowNumber: number; field: string; severity: string; message: string }[];
}

interface DataEntryToolbarProps {
  datasetName: string;
  countryCode: string;
  fiscalYear: number;
  canEdit: boolean;
  addLabel?: string;
  onAddClick?: () => void;
  onImported?: () => void;
}

export function DataEntryToolbar({
  datasetName,
  countryCode,
  fiscalYear,
  canEdit,
  addLabel = '+ Add / Edit',
  onAddClick,
  onImported,
}: DataEntryToolbarProps) {
  const [showImport, setShowImport] = useState(false);
  const [mode, setMode] = useState<'APPEND' | 'REPLACE'>('APPEND');
  const [file, setFile] = useState<File | null>(null);
  const [dryRun, setDryRun] = useState<DryRunResult | null>(null);
  const [statusMsg, setStatusMsg] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const handleDownloadTemplate = async () => {
    const token = getAccessToken();
    const res = await fetch(`/api/v1/imports/templates/${datasetName}`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
      credentials: 'include',
    });
    if (!res.ok) return;
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `hammer-template-${datasetName.toLowerCase()}-v1.xlsx`;
    a.click();
    URL.revokeObjectURL(url);
  };

  const handleDryRun = async () => {
    if (!file) return;
    setBusy(true);
    setErrorMsg(null);
    setStatusMsg(null);
    try {
      const form = new FormData();
      form.append('countryCode', countryCode);
      form.append('fiscalYear', String(fiscalYear));
      form.append('datasetName', datasetName);
      form.append('mode', mode);
      form.append('file', file);

      const res = await apiRequest<DryRunResult>('/api/v1/imports/dry-run', {
        method: 'POST',
        body: form,
      });
      setDryRun(res);
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Dry-run failed.');
    } finally {
      setBusy(false);
    }
  };

  const handleCommit = async () => {
    if (!dryRun) return;
    setBusy(true);
    setErrorMsg(null);
    try {
      await apiRequest(`/api/v1/imports/${dryRun.batchId}/commit`, {
        method: 'POST',
        body: JSON.stringify({ commitValidOnly: false }),
      });
      setStatusMsg('Import committed atomically.');
      setShowImport(false);
      setDryRun(null);
      setFile(null);
      onImported?.();
    } catch (err) {
      setErrorMsg(err instanceof ApiError ? err.detail : 'Commit failed.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        {onAddClick && (
          <button
            type="button"
            disabled={!canEdit}
            onClick={onAddClick}
            className="inline-flex items-center gap-1 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white hover:bg-indigo-700 disabled:opacity-40"
          >
            <Plus className="h-3.5 w-3.5" aria-hidden="true" />
            <span>{addLabel.replace(/^\+\s*/, '')}</span>
          </button>
        )}

        <button
          type="button"
          disabled={!canEdit}
          onClick={() => setShowImport(true)}
          className="inline-flex items-center gap-1 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40"
        >
          <Upload className="h-3.5 w-3.5" aria-hidden="true" />
          <span>Import Excel</span>
        </button>

        <button
          type="button"
          disabled={!canEdit}
          onClick={() =>
            setStatusMsg(`Integration sync for ${datasetName} uses configured country connectors.`)
          }
          className="inline-flex items-center gap-1 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40"
        >
          <RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />
          <span>Sync from Integration</span>
        </button>
      </div>

      {statusMsg && (
        <p className="mt-2 text-xs text-emerald-700" role="status">
          {statusMsg}
        </p>
      )}

      {showImport && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label={`Import ${datasetName}`}
          className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
        >
          <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-xl">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="text-base font-semibold text-slate-900">
                Excel / CSV Import — {datasetName}
              </h3>
              <button
                type="button"
                onClick={() => setShowImport(false)}
                aria-label="Close import modal"
                className="rounded p-1 text-slate-500 hover:bg-slate-100"
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            {errorMsg && (
              <p role="alert" className="mb-3 rounded bg-rose-50 p-2.5 text-xs text-rose-700">
                {errorMsg}
              </p>
            )}

            <div className="space-y-4 text-sm">
              <div className="flex items-center justify-between rounded-lg bg-slate-50 p-3">
                <span className="text-xs text-slate-600">Download exact v1 .xlsx template:</span>
                <button
                  type="button"
                  onClick={() => void handleDownloadTemplate()}
                  className="inline-flex items-center gap-1 rounded border border-slate-300 bg-white px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                >
                  <Download className="h-3.5 w-3.5" aria-hidden="true" />
                  <span>Template (.xlsx)</span>
                </button>
              </div>

              <div>
                <label htmlFor="imp-mode" className="block text-xs font-medium text-slate-700">
                  Import Mode (BR-23)
                </label>
                <select
                  id="imp-mode"
                  value={mode}
                  onChange={(e) => setMode(e.target.value as 'APPEND' | 'REPLACE')}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
                >
                  <option value="APPEND">APPEND (Preserve existing rows)</option>
                  <option value="REPLACE">REPLACE (Overwrite editable rows)</option>
                </select>
              </div>

              <div>
                <label htmlFor="imp-file" className="block text-xs font-medium text-slate-700">
                  Upload .xlsx or .csv (max 10 MB)
                </label>
                <input
                  id="imp-file"
                  type="file"
                  accept=".xlsx,.csv"
                  onChange={(e) => {
                    setFile(e.target.files?.[0] ?? null);
                    setDryRun(null);
                  }}
                  className="mt-1 w-full text-xs"
                />
              </div>

              {dryRun && (
                <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs">
                  <p className="font-semibold text-slate-900">
                    Dry-Run Preview: {dryRun.validRows} valid, {dryRun.warningRows} warnings,{' '}
                    {dryRun.errorRows} errors (of {dryRun.totalRows} rows)
                  </p>
                  {dryRun.isDuplicateFile && (
                    <p className="mt-1 text-amber-700">
                      Warning: this file hash was previously committed.
                    </p>
                  )}
                  {dryRun.errors.slice(0, 5).map((e, idx) => (
                    <p key={idx} className="mt-1 text-rose-700">
                      Row {e.rowNumber} ({e.field}): {e.message}
                    </p>
                  ))}
                </div>
              )}

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setShowImport(false)}
                  className="rounded-lg border border-slate-300 px-3 py-1.5 text-xs font-medium"
                >
                  Cancel
                </button>
                {!dryRun ? (
                  <button
                    type="button"
                    disabled={!file || busy}
                    onClick={() => void handleDryRun()}
                    className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white disabled:opacity-40"
                  >
                    {busy ? 'Validating...' : 'Run Dry-Run Preview'}
                  </button>
                ) : (
                  <button
                    type="button"
                    disabled={dryRun.errorRows > 0 || busy}
                    onClick={() => void handleCommit()}
                    className="rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-medium text-white disabled:opacity-40"
                  >
                    {busy ? 'Committing...' : 'Confirm & Commit'}
                  </button>
                )}
              </div>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
