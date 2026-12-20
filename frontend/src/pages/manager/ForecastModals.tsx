import { X } from 'lucide-react';
import { useState } from 'react';
import { FormattedNumberInput } from '../../components/common/FormattedNumberInput';
import { MONTHS, type DurationUnit } from '../../types/forecast';

const PROJECT_SECTORS = [
  'TE',
  'CW',
  'MS-TE',
  'MS-OF',
  'OSP',
  'FIBER-FTTH',
  'FIBER-OSP',
  'OPTIMIZATION',
  'OUTSOURCING',
  'Others',
] as const;

export function AddProjectModal({
  onClose,
  onSubmit,
}: {
  onClose: () => void;
  onSubmit: (payload: {
    code: string;
    customer: string;
    name: string;
    sector: string;
    qbCostCenter: string;
    paymentTermsValue: number;
    paymentTermsUnit: DurationUnit;
    openingAccruedRevenueLocal: number;
    openingAccountsReceivableLocal: number;
    accruedInvoicingSchedule: number[];
  }) => Promise<void>;
}) {
  const [code, setCode] = useState('');
  const [customer, setCustomer] = useState('');
  const [name, setName] = useState('');
  const [sector, setSector] = useState('TE');
  const [qbCostCenter, setQbCostCenter] = useState('');
  const [paymentTermsValue, setPaymentTermsValue] = useState(1);
  const [paymentTermsUnit, setPaymentTermsUnit] = useState<DurationUnit>('MONTHS');
  const [openingAccrued, setOpeningAccrued] = useState(0);
  const [openingAr, setOpeningAr] = useState(0);
  const [accruedSchedule, setAccruedSchedule] = useState<number[]>(Array(12).fill(0));
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const splitJanJun = () => {
    const perMonth = Math.round(openingAccrued / 6);
    setAccruedSchedule(MONTHS.map((_, i) => (i < 6 ? perMonth : 0)));
  };

  const splitAll12 = () => {
    const perMonth = Math.round(openingAccrued / 12);
    setAccruedSchedule(Array(12).fill(perMonth));
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await onSubmit({
        code,
        customer,
        name,
        sector,
        qbCostCenter,
        paymentTermsValue,
        paymentTermsUnit,
        openingAccruedRevenueLocal: openingAccrued,
        openingAccountsReceivableLocal: openingAr,
        accruedInvoicingSchedule: accruedSchedule,
      });
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to add project.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="add-proj-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="max-h-[90vh] w-full max-w-2xl overflow-y-auto rounded-xl bg-white p-6 shadow-xl">
        <div className="mb-4 flex items-center justify-between">
          <h2 id="add-proj-title" className="text-lg font-semibold text-slate-900">
            Add New Project
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="rounded p-1 text-slate-500 hover:bg-slate-100"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {error && (
          <p role="alert" className="mb-3 rounded bg-rose-50 p-2.5 text-xs text-rose-700">
            {error}
          </p>
        )}

        <form onSubmit={handleSubmit} className="space-y-4 text-sm">
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label htmlFor="ap-code" className="block text-xs font-medium text-slate-700">
                Project Code
              </label>
              <input
                id="ap-code"
                required
                value={code}
                onChange={(e) => setCode(e.target.value)}
                placeholder="BENIN-19"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              />
            </div>
            <div>
              <label htmlFor="ap-customer" className="block text-xs font-medium text-slate-700">
                Customer
              </label>
              <input
                id="ap-customer"
                required
                value={customer}
                onChange={(e) => setCustomer(e.target.value)}
                placeholder="Huawei"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              />
            </div>
          </div>

          <div className="grid grid-cols-3 gap-3">
            <div className="col-span-2">
              <label htmlFor="ap-name" className="block text-xs font-medium text-slate-700">
                Project Name
              </label>
              <input
                id="ap-name"
                required
                value={name}
                onChange={(e) => setName(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              />
            </div>
            <div>
              <label htmlFor="ap-sector" className="block text-xs font-medium text-slate-700">
                Sector
              </label>
              <select
                id="ap-sector"
                required
                value={sector}
                onChange={(e) => setSector(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5"
              >
                {PROJECT_SECTORS.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-3 gap-3">
            <div>
              <label htmlFor="ap-qb" className="block text-xs font-medium text-slate-700">
                QB Cost Center
              </label>
              <input
                id="ap-qb"
                required
                value={qbCostCenter}
                onChange={(e) => setQbCostCenter(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              />
            </div>
            <div>
              <label htmlFor="ap-terms" className="block text-xs font-medium text-slate-700">
                Payment Terms
              </label>
              <FormattedNumberInput
                id="ap-terms"
                min={0}
                maxDecimals={0}
                value={paymentTermsValue}
                onChange={(val) => setPaymentTermsValue(val)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-right"
              />
            </div>
            <div>
              <label htmlFor="ap-unit" className="block text-xs font-medium text-slate-700">
                Unit
              </label>
              <select
                id="ap-unit"
                value={paymentTermsUnit}
                onChange={(e) => setPaymentTermsUnit(e.target.value as DurationUnit)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              >
                <option value="DAYS">DAYS</option>
                <option value="MONTHS">MONTHS</option>
              </select>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label htmlFor="ap-acc" className="block text-xs font-medium text-slate-700">
                Opening Accrued Revenues Balance
              </label>
              <FormattedNumberInput
                id="ap-acc"
                min={0}
                maxDecimals={2}
                value={openingAccrued}
                onChange={(val) => setOpeningAccrued(val)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-right"
              />
            </div>
            <div>
              <label htmlFor="ap-ar" className="block text-xs font-medium text-slate-700">
                Opening Accounts Receivable Balance
              </label>
              <FormattedNumberInput
                id="ap-ar"
                min={0}
                maxDecimals={2}
                value={openingAr}
                onChange={(val) => setOpeningAr(val)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-right"
              />
            </div>
          </div>

          {/* BR-12: Dynamic Accrued Invoicing Schedule revealed whenever Opening Accrued > 0 */}
          {openingAccrued > 0 && (
            <div
              aria-label="Opening Accrued Invoicing Schedule"
              className="rounded-lg border border-indigo-200 bg-indigo-50 p-3"
            >
              <div className="mb-2 flex items-center justify-between">
                <span className="text-xs font-semibold text-indigo-900">
                  Accrued Revenues Invoicing Schedule (BR-12)
                </span>
                <div className="flex gap-2">
                  <button
                    type="button"
                    onClick={splitJanJun}
                    className="rounded bg-white px-2 py-0.5 text-xs font-medium text-indigo-700"
                  >
                    Split Jan–Jun
                  </button>
                  <button
                    type="button"
                    onClick={splitAll12}
                    className="rounded bg-white px-2 py-0.5 text-xs font-medium text-indigo-700"
                  >
                    Split 12 Mos
                  </button>
                </div>
              </div>
              <div className="grid grid-cols-4 gap-2 sm:grid-cols-6">
                {MONTHS.map((m, idx) => (
                  <div key={m}>
                    <label className="block text-[10px] text-indigo-800">{m}</label>
                    <FormattedNumberInput
                      min={0}
                      maxDecimals={2}
                      value={accruedSchedule[idx]}
                      onChange={(val) => {
                        const next = [...accruedSchedule];
                        next[idx] = val;
                        setAccruedSchedule(next);
                      }}
                      className="w-full rounded border border-indigo-200 bg-white px-1.5 py-1 text-right text-xs"
                    />
                  </div>
                ))}
              </div>
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-4 py-2 text-xs font-medium"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-lg bg-indigo-600 px-4 py-2 text-xs font-medium text-white disabled:opacity-50"
            >
              {submitting ? 'Creating...' : 'Create Project'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function AddSiteTypeModal({
  onClose,
  onAdd,
}: {
  onClose: () => void;
  onAdd: (typeCode: string, description: string, unitPriceLocal: number) => void;
}) {
  const [typeCode, setTypeCode] = useState('A');
  const [description, setDescription] = useState('');
  const [unitPrice, setUnitPrice] = useState(0);

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Add Site Type"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl">
        <h2 className="mb-4 text-lg font-semibold text-slate-900">Add Site Type</h2>
        <div className="space-y-3 text-sm">
          <div>
            <label htmlFor="st-code" className="block text-xs font-medium text-slate-700">
              Type Code
            </label>
            <input
              id="st-code"
              value={typeCode}
              onChange={(e) => setTypeCode(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
            />
          </div>
          <div>
            <label htmlFor="st-desc" className="block text-xs font-medium text-slate-700">
              Description
            </label>
            <input
              id="st-desc"
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
            />
          </div>
          <div>
            <label htmlFor="st-price" className="block text-xs font-medium text-slate-700">
              Unit Price (Local)
            </label>
            <FormattedNumberInput
              id="st-price"
              min={0}
              maxDecimals={4}
              value={unitPrice}
              onChange={(val) => setUnitPrice(val)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-right"
            />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-3 py-1.5 text-xs"
            >
              Cancel
            </button>
            <button
              type="button"
              onClick={() => {
                onAdd(typeCode, description || typeCode, unitPrice);
                onClose();
              }}
              className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white"
            >
              Add Site Type
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

export function AddGaLineModal({
  onClose,
  onAdd,
}: {
  onClose: () => void;
  onAdd: (department: string, category: string, qbAccountCode: string, monthlyAmount: number) => void;
}) {
  const [department, setDepartment] = useState('Executive & Admin');
  const [category, setCategory] = useState('');
  const [qbAccountCode, setQbAccountCode] = useState('2041');
  const [monthlyAmount, setMonthlyAmount] = useState(0);

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Add Country G&A Line"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl">
        <h2 className="mb-4 text-lg font-semibold text-slate-900">Add Country G&amp;A Line</h2>
        <div className="space-y-3 text-sm">
          <div>
            <label htmlFor="ga-dept" className="block text-xs font-medium text-slate-700">
              Department
            </label>
            <input
              id="ga-dept"
              value={department}
              onChange={(e) => setDepartment(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
            />
          </div>
          <div>
            <label htmlFor="ga-cat" className="block text-xs font-medium text-slate-700">
              Category
            </label>
            <input
              id="ga-cat"
              value={category}
              onChange={(e) => setCategory(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
            />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label htmlFor="ga-qb" className="block text-xs font-medium text-slate-700">
                QB Account Code
              </label>
              <input
                id="ga-qb"
                value={qbAccountCode}
                onChange={(e) => setQbAccountCode(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5"
              />
            </div>
            <div>
              <label htmlFor="ga-amt" className="block text-xs font-medium text-slate-700">
                Monthly Amount
              </label>
              <FormattedNumberInput
                id="ga-amt"
                min={0}
                maxDecimals={2}
                value={monthlyAmount}
                onChange={(val) => setMonthlyAmount(val)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-1.5 text-right"
              />
            </div>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-3 py-1.5 text-xs"
            >
              Cancel
            </button>
            <button
              type="button"
              onClick={() => {
                onAdd(department, category || 'General', qbAccountCode, monthlyAmount);
                onClose();
              }}
              className="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white"
            >
              Add G&amp;A Line
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

export function SubmitForecastModal({
  targetLabel,
  onClose,
  onConfirm,
}: {
  targetLabel: string;
  onClose: () => void;
  onConfirm: () => Promise<void>;
}) {
  const [submitting, setSubmitting] = useState(false);

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Confirm Forecast Submission"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl">
        <h2 className="text-lg font-semibold text-slate-900">Submit Annual Forecast?</h2>
        <p className="mt-2 text-sm text-slate-600">
          This will submit the forecast to <strong>{targetLabel}</strong> for review. Direct draft
          editing will be locked while under review.
        </p>
        <div className="mt-5 flex justify-end gap-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-slate-300 px-4 py-2 text-xs font-medium"
          >
            Cancel
          </button>
          <button
            type="button"
            disabled={submitting}
            onClick={async () => {
              setSubmitting(true);
              try {
                await onConfirm();
                onClose();
              } finally {
                setSubmitting(false);
              }
            }}
            className="rounded-lg bg-indigo-600 px-4 py-2 text-xs font-medium text-white"
          >
            {submitting ? 'Submitting...' : 'Confirm Submit'}
          </button>
        </div>
      </div>
    </div>
  );
}
