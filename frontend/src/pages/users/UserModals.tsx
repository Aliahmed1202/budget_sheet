import { X } from 'lucide-react';
import { useState } from 'react';
import {
  ROLE_LABELS,
  type AuthProvider,
  type ReferenceCountry,
  type UserDetail,
  type UserRole,
  type UserSummary,
} from '../../types/auth';

interface CreateModalProps {
  isAdmin: boolean;
  managerCountryCode: string | null;
  countries: ReferenceCountry[];
  initialRole?: UserRole;
  initialCountryCode?: string;
  onClose: () => void;
  onSubmit: (payload: {
    fullName: string;
    email: string;
    role: UserRole;
    countryCode: string | null;
    authProvider: AuthProvider;
    mfaEnforced: boolean;
  }) => Promise<void>;
}

export function CreateUserModal({
  isAdmin,
  managerCountryCode,
  countries,
  initialRole,
  initialCountryCode,
  onClose,
  onSubmit,
}: CreateModalProps) {
  const allowedRoles: UserRole[] = isAdmin
    ? ['HIGH_BOARD', 'COUNTRY_MANAGER', 'COUNTRY_FINANCE', 'COUNTRY_HR', 'SYSTEM_ADMIN']
    : ['COUNTRY_FINANCE', 'COUNTRY_HR'];

  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<UserRole>(initialRole ?? allowedRoles[0]);
  const [countryCode, setCountryCode] = useState<string>(
    isAdmin ? (initialCountryCode ?? 'BJ') : (managerCountryCode ?? ''),
  );
  const [authProvider, setAuthProvider] = useState<AuthProvider>('LOCAL');
  const [mfaEnforced, setMfaEnforced] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const needsCountry =
    role === 'COUNTRY_MANAGER' || role === 'COUNTRY_FINANCE' || role === 'COUNTRY_HR';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await onSubmit({
        fullName,
        email,
        role,
        countryCode: needsCountry ? countryCode : null,
        authProvider,
        mfaEnforced,
      });
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create user.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="create-user-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-xl">
        <div className="mb-4 flex items-center justify-between">
          <h2 id="create-user-title" className="text-lg font-semibold text-slate-900">
            Create / Invite User
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="rounded-lg p-1 text-slate-500 hover:bg-slate-100"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {error && (
          <p role="alert" className="mb-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-700">
            {error}
          </p>
        )}

        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label htmlFor="cu-name" className="block text-sm font-medium text-slate-700">
              Full Name
            </label>
            <input
              id="cu-name"
              type="text"
              required
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div>
            <label htmlFor="cu-email" className="block text-sm font-medium text-slate-700">
              Work Email
            </label>
            <input
              id="cu-email"
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div className="grid grid-cols-2 gap-4">
            <div>
              <label htmlFor="cu-role" className="block text-sm font-medium text-slate-700">
                Role
              </label>
              <select
                id="cu-role"
                value={role}
                onChange={(e) => setRole(e.target.value as UserRole)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                {allowedRoles.map((r) => (
                  <option key={r} value={r}>
                    {ROLE_LABELS[r]}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="cu-country" className="block text-sm font-medium text-slate-700">
                Country
              </label>
              {isAdmin ? (
                <select
                  id="cu-country"
                  disabled={!needsCountry}
                  value={needsCountry ? countryCode : ''}
                  onChange={(e) => setCountryCode(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-100"
                >
                  {!needsCountry && <option value="">Global (No Country)</option>}
                  {countries.map((c) => (
                    <option key={c.countryCode} value={c.countryCode}>
                      {c.countryCode} — {c.name}
                    </option>
                  ))}
                </select>
              ) : (
                <input
                  id="cu-country"
                  type="text"
                  readOnly
                  value={managerCountryCode ?? ''}
                  className="mt-1 w-full rounded-lg border border-slate-200 bg-slate-100 px-3 py-2 text-sm text-slate-700"
                />
              )}
            </div>
          </div>

          <div className="grid grid-cols-2 gap-4">
            <div>
              <label htmlFor="cu-provider" className="block text-sm font-medium text-slate-700">
                Auth Provider
              </label>
              <select
                id="cu-provider"
                value={authProvider}
                onChange={(e) => setAuthProvider(e.target.value as AuthProvider)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                <option value="LOCAL">Local Account</option>
                <option value="ENTRA">Microsoft Entra ID</option>
              </select>
            </div>

            <div className="flex items-end pb-2">
              <label className="flex items-center gap-2 text-sm text-slate-700">
                <input
                  type="checkbox"
                  checked={mfaEnforced || role === 'HIGH_BOARD' || role === 'SYSTEM_ADMIN'}
                  disabled={role === 'HIGH_BOARD' || role === 'SYSTEM_ADMIN'}
                  onChange={(e) => setMfaEnforced(e.target.checked)}
                />
                <span>Require MFA</span>
              </label>
            </div>
          </div>

          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              {submitting ? 'Saving...' : 'Create User'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

interface EditModalProps {
  user: UserSummary;
  isAdmin: boolean;
  countries: ReferenceCountry[];
  onClose: () => void;
  onSubmit: (payload: {
    fullName: string;
    role: UserRole;
    countryCode: string | null;
    mfaEnforced: boolean;
    reason: string | null;
    rowVersionBase64: string;
  }) => Promise<void>;
}

export function EditUserModal({
  user,
  isAdmin,
  countries,
  onClose,
  onSubmit,
}: EditModalProps) {
  const [fullName, setFullName] = useState(user.fullName);
  const [role, setRole] = useState<UserRole>(user.role);
  const [countryCode, setCountryCode] = useState(user.countryCode ?? '');
  const [mfaEnforced, setMfaEnforced] = useState(user.mfaEnforced);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const needsCountry =
    role === 'COUNTRY_MANAGER' || role === 'COUNTRY_FINANCE' || role === 'COUNTRY_HR';
  const roleOrCountryChanged =
    role !== user.role || (needsCountry ? countryCode : null) !== user.countryCode;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await onSubmit({
        fullName,
        role,
        countryCode: needsCountry ? countryCode : null,
        mfaEnforced,
        reason: roleOrCountryChanged ? reason : null,
        rowVersionBase64: user.rowVersionBase64,
      });
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update user.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="edit-user-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-xl">
        <div className="mb-4 flex items-center justify-between">
          <h2 id="edit-user-title" className="text-lg font-semibold text-slate-900">
            Edit User — {user.email}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close modal"
            className="rounded-lg p-1 text-slate-500 hover:bg-slate-100"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {error && (
          <p role="alert" className="mb-4 rounded-lg bg-rose-50 p-3 text-sm text-rose-700">
            {error}
          </p>
        )}

        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label htmlFor="eu-name" className="block text-sm font-medium text-slate-700">
              Full Name
            </label>
            <input
              id="eu-name"
              type="text"
              required
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          {isAdmin && (
            <div className="grid grid-cols-2 gap-4">
              <div>
                <label htmlFor="eu-role" className="block text-sm font-medium text-slate-700">
                  Role
                </label>
                <select
                  id="eu-role"
                  value={role}
                  onChange={(e) => setRole(e.target.value as UserRole)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                >
                  {(
                    [
                      'HIGH_BOARD',
                      'COUNTRY_MANAGER',
                      'COUNTRY_FINANCE',
                      'COUNTRY_HR',
                      'SYSTEM_ADMIN',
                    ] as UserRole[]
                  ).map((r) => (
                    <option key={r} value={r}>
                      {ROLE_LABELS[r]}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label htmlFor="eu-country" className="block text-sm font-medium text-slate-700">
                  Country
                </label>
                <select
                  id="eu-country"
                  disabled={!needsCountry}
                  value={needsCountry ? countryCode : ''}
                  onChange={(e) => setCountryCode(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-100"
                >
                  {!needsCountry && <option value="">Global</option>}
                  {countries.map((c) => (
                    <option key={c.countryCode} value={c.countryCode}>
                      {c.countryCode} — {c.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>
          )}

          {roleOrCountryChanged && (
            <div className="rounded-lg border border-amber-200 bg-amber-50 p-3">
              <p className="mb-2 text-xs font-medium text-amber-800">
                Changing role or country immediately alters data-access scope. Provide a reason:
              </p>
              <input
                type="text"
                required
                placeholder="Reason for role/country change"
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                className="w-full rounded-lg border border-amber-300 bg-white px-3 py-1.5 text-sm"
              />
            </div>
          )}

          <label className="flex items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              checked={mfaEnforced || role === 'HIGH_BOARD' || role === 'SYSTEM_ADMIN'}
              disabled={role === 'HIGH_BOARD' || role === 'SYSTEM_ADMIN'}
              onChange={(e) => setMfaEnforced(e.target.checked)}
            />
            <span>Enforce MFA</span>
          </label>

          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700"
            >
              {submitting ? 'Saving...' : 'Save Changes'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

interface DeactivateModalProps {
  user: UserSummary;
  onClose: () => void;
  onConfirm: (reason: string) => Promise<void>;
}

export function DeactivateUserModal({ user, onClose, onConfirm }: DeactivateModalProps) {
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await onConfirm(reason);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to deactivate user.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="deact-title"
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
    >
      <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-xl">
        <h2 id="deact-title" className="text-lg font-semibold text-slate-900">
          Deactivate {user.fullName}?
        </h2>
        <p className="mt-1 text-sm text-slate-600">
          This will immediately revoke all active sessions and block sign-in while preserving audit
          history.
        </p>

        {error && (
          <p role="alert" className="mt-3 rounded-lg bg-rose-50 p-2.5 text-sm text-rose-700">
            {error}
          </p>
        )}

        <form onSubmit={handleSubmit} className="mt-4 space-y-4">
          <div>
            <label htmlFor="deact-reason" className="block text-sm font-medium text-slate-700">
              Mandatory Reason
            </label>
            <input
              id="deact-reason"
              type="text"
              required
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="e.g. Role transfer / offboarding"
              className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>
          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-lg bg-rose-600 px-4 py-2 text-sm font-medium text-white hover:bg-rose-700"
            >
              {submitting ? 'Deactivating...' : 'Deactivate User'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function UserDetailDrawer({
  detail,
  onClose,
}: {
  detail: UserDetail;
  onClose: () => void;
}) {
  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="User details"
      className="fixed inset-y-0 right-0 z-50 w-full max-w-lg overflow-y-auto border-l border-slate-200 bg-white p-6 shadow-2xl"
    >
      <div className="mb-6 flex items-center justify-between border-b border-slate-200 pb-4">
        <div>
          <h2 className="text-lg font-semibold text-slate-900">{detail.user.fullName}</h2>
          <p className="text-sm text-slate-500">{detail.user.email}</p>
        </div>
        <button
          type="button"
          onClick={onClose}
          aria-label="Close drawer"
          className="rounded-lg p-1 text-slate-500 hover:bg-slate-100"
        >
          <X className="h-5 w-5" />
        </button>
      </div>

      <div className="space-y-6">
        <section>
          <h3 className="mb-2 text-sm font-semibold text-slate-900">Profile Summary</h3>
          <dl className="grid grid-cols-2 gap-2 rounded-lg bg-slate-50 p-3 text-xs">
            <div>
              <dt className="text-slate-500">Role</dt>
              <dd className="font-medium text-slate-900">{ROLE_LABELS[detail.user.role]}</dd>
            </div>
            <div>
              <dt className="text-slate-500">Country</dt>
              <dd className="font-medium text-slate-900">{detail.user.countryCode ?? 'GLOBAL'}</dd>
            </div>
            <div>
              <dt className="text-slate-500">Status</dt>
              <dd className="font-medium text-slate-900">{detail.user.status}</dd>
            </div>
            <div>
              <dt className="text-slate-500">Auth / MFA</dt>
              <dd className="font-medium text-slate-900">
                {detail.user.authProvider} / {detail.user.mfaEnabled ? 'Enabled' : 'Off'}
              </dd>
            </div>
          </dl>
        </section>

        <section>
          <h3 className="mb-2 text-sm font-semibold text-slate-900">
            Active Sessions ({detail.activeSessions.length})
          </h3>
          {detail.activeSessions.length === 0 ? (
            <p className="text-xs text-slate-500">No active sessions.</p>
          ) : (
            <ul className="space-y-2 text-xs">
              {detail.activeSessions.map((s) => (
                <li key={s.id} className="rounded-lg border border-slate-200 p-2.5">
                  <p className="font-medium text-slate-900">{s.ipAddress ?? 'Unknown IP'}</p>
                  <p className="text-slate-500">{s.userAgent ?? 'Unknown client'}</p>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section>
          <h3 className="mb-2 text-sm font-semibold text-slate-900">
            Audit History ({detail.auditHistory.length})
          </h3>
          <ul className="space-y-2 text-xs">
            {detail.auditHistory.map((a) => (
              <li key={a.id} className="rounded-lg border border-slate-200 p-2.5">
                <div className="flex items-center justify-between">
                  <span className="font-semibold text-indigo-700">{a.action}</span>
                  <span className="text-slate-400">
                    {new Date(a.timestampUtc).toLocaleString()}
                  </span>
                </div>
                <p className="mt-1 text-slate-700">{a.details}</p>
                <p className="mt-0.5 text-slate-400">By {a.actorName}</p>
              </li>
            ))}
          </ul>
        </section>
      </div>
    </div>
  );
}
