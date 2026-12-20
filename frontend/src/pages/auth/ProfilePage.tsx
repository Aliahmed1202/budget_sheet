import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { KeyRound, Laptop, ShieldCheck, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { useAuth } from '../../context/AuthContext';
import { apiRequest, ApiError, setAccessToken } from '../../lib/apiClient';
import type { LoginResponse, MfaSetupResponse, SessionItem } from '../../types/auth';

export function ProfilePage() {
  const { user, refreshUser, logoutAll } = useAuth();
  const queryClient = useQueryClient();

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [passwordMessage, setPasswordMessage] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);

  const [mfaSetup, setMfaSetup] = useState<MfaSetupResponse | null>(null);
  const [mfaCode, setMfaCode] = useState('');
  const [mfaMessage, setMfaMessage] = useState<string | null>(null);
  const [mfaError, setMfaError] = useState<string | null>(null);

  const sessionsQuery = useQuery({
    queryKey: ['auth', 'sessions'],
    queryFn: () => apiRequest<SessionItem[]>('/api/v1/auth/sessions'),
  });

  const revokeSessionMutation = useMutation({
    mutationFn: (sessionId: string) =>
      apiRequest<void>(`/api/v1/auth/sessions/${sessionId}`, { method: 'DELETE' }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['auth', 'sessions'] });
    },
  });

  const handlePasswordChange = async (e: React.FormEvent) => {
    e.preventDefault();
    setPasswordError(null);
    setPasswordMessage(null);
    try {
      await apiRequest<void>('/api/v1/auth/password/change', {
        method: 'POST',
        body: JSON.stringify({ currentPassword, newPassword }),
      });
      setCurrentPassword('');
      setNewPassword('');
      setPasswordMessage('Password updated successfully.');
      await refreshUser();
    } catch (err) {
      setPasswordError(err instanceof ApiError ? err.detail : 'Failed to change password.');
    }
  };

  const handleStartMfa = async () => {
    setMfaError(null);
    setMfaMessage(null);
    try {
      const setup = await apiRequest<MfaSetupResponse>('/api/v1/auth/mfa/setup', {
        method: 'POST',
      });
      setMfaSetup(setup);
    } catch (err) {
      setMfaError(err instanceof ApiError ? err.detail : 'Could not initiate MFA setup.');
    }
  };

  const handleConfirmMfa = async (e: React.FormEvent) => {
    e.preventDefault();
    setMfaError(null);
    try {
      const res = await apiRequest<LoginResponse>('/api/v1/auth/mfa/confirm', {
        method: 'POST',
        body: JSON.stringify({ code: mfaCode }),
      });
      if (res.accessToken) {
        setAccessToken(res.accessToken);
      }
      setMfaSetup(null);
      setMfaCode('');
      setMfaMessage('MFA is now enabled on your account.');
      await refreshUser();
    } catch (err) {
      setMfaError(err instanceof ApiError ? err.detail : 'Invalid TOTP code.');
    }
  };

  if (!user) return null;

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <div>
        <h1 className="text-2xl font-semibold text-slate-900">Profile &amp; Security</h1>
        <p className="text-sm text-slate-600">
          Manage your password, two-factor authentication (TOTP), and active sessions.
        </p>
      </div>

      {(user.mustChangePassword || (user.mfaEnforced && !user.mfaEnabled)) && (
        <div
          role="alert"
          className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800"
        >
          Security action required:
          {user.mustChangePassword && ' Please change your temporary password.'}
          {user.mfaEnforced && !user.mfaEnabled && ' Please enroll TOTP MFA.'}
        </div>
      )}

      <div className="grid gap-6 md:grid-cols-2">
        <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
          <div className="mb-4 flex items-center gap-2">
            <KeyRound className="h-5 w-5 text-indigo-600" aria-hidden="true" />
            <h2 className="text-lg font-semibold text-slate-900">Change Password</h2>
          </div>

          {passwordError && (
            <p className="mb-3 rounded-lg bg-rose-50 p-2.5 text-xs text-rose-700">
              {passwordError}
            </p>
          )}
          {passwordMessage && (
            <p className="mb-3 rounded-lg bg-emerald-50 p-2.5 text-xs text-emerald-700">
              {passwordMessage}
            </p>
          )}

          <form onSubmit={handlePasswordChange} className="space-y-3">
            <div>
              <label htmlFor="cur-pass" className="block text-sm font-medium text-slate-700">
                Current Password
              </label>
              <input
                id="cur-pass"
                type="password"
                required
                value={currentPassword}
                onChange={(e) => setCurrentPassword(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label htmlFor="new-pass" className="block text-sm font-medium text-slate-700">
                New Password (min 12 chars)
              </label>
              <input
                id="new-pass"
                type="password"
                required
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <button
              type="submit"
              className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-700"
            >
              Update Password
            </button>
          </form>
        </section>

        <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
          <div className="mb-4 flex items-center gap-2">
            <ShieldCheck className="h-5 w-5 text-emerald-600" aria-hidden="true" />
            <h2 className="text-lg font-semibold text-slate-900">Two-Factor Authentication</h2>
          </div>

          <p className="mb-4 text-sm text-slate-600">
            Status:{' '}
            <span className="font-medium text-slate-900">
              {user.mfaEnabled ? 'Enabled (TOTP)' : 'Not Enrolled'}
            </span>
          </p>

          {mfaError && (
            <p className="mb-3 rounded-lg bg-rose-50 p-2.5 text-xs text-rose-700">{mfaError}</p>
          )}
          {mfaMessage && (
            <p className="mb-3 rounded-lg bg-emerald-50 p-2.5 text-xs text-emerald-700">
              {mfaMessage}
            </p>
          )}

          {mfaSetup ? (
            <form onSubmit={handleConfirmMfa} className="space-y-3">
              <div className="rounded-lg bg-slate-50 p-3 text-xs">
                <p className="font-medium text-slate-700">Authenticator Secret (Base32):</p>
                <code className="mt-1 block break-all font-mono text-slate-900">
                  {mfaSetup.base32Secret}
                </code>
              </div>
              <div>
                <label htmlFor="totp-confirm" className="block text-sm font-medium text-slate-700">
                  Enter 6-digit code
                </label>
                <input
                  id="totp-confirm"
                  type="text"
                  required
                  value={mfaCode}
                  onChange={(e) => setMfaCode(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <button
                type="submit"
                className="rounded-lg bg-emerald-600 px-4 py-2 text-sm font-medium text-white hover:bg-emerald-700"
              >
                Confirm &amp; Enable MFA
              </button>
            </form>
          ) : (
            <button
              type="button"
              onClick={handleStartMfa}
              className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              {user.mfaEnabled ? 'Rotate TOTP Secret' : 'Set Up TOTP MFA'}
            </button>
          )}
        </section>
      </div>

      <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
        <div className="mb-4 flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Laptop className="h-5 w-5 text-slate-600" aria-hidden="true" />
            <h2 className="text-lg font-semibold text-slate-900">Active Sessions</h2>
          </div>
          <button
            type="button"
            onClick={() => void logoutAll()}
            className="rounded-lg border border-rose-200 bg-rose-50 px-3 py-1.5 text-xs font-medium text-rose-700 hover:bg-rose-100"
          >
            Sign Out Everywhere
          </button>
        </div>

        <div className="divide-y divide-slate-100">
          {sessionsQuery.data?.map((s) => (
            <div key={s.id} className="flex items-center justify-between py-3 text-sm">
              <div>
                <p className="font-medium text-slate-900">
                  {s.ipAddress ?? 'Unknown IP'} {s.isCurrent && '(Current)'}
                </p>
                <p className="text-xs text-slate-500">
                  {s.userAgent ?? 'Unknown client'} &bull; Last active{' '}
                  {new Date(s.lastActivityAtUtc).toLocaleString()}
                </p>
              </div>
              {!s.isCurrent && (
                <button
                  type="button"
                  onClick={() => revokeSessionMutation.mutate(s.id)}
                  aria-label={`Revoke session ${s.id}`}
                  className="inline-flex items-center gap-1 rounded-md px-2.5 py-1 text-xs font-medium text-rose-600 hover:bg-rose-50"
                >
                  <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                  <span>Revoke</span>
                </button>
              )}
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
