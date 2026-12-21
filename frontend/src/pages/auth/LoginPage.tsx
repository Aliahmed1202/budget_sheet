import { zodResolver } from '@hookform/resolvers/zod';
import { KeyRound, Lock, ShieldAlert } from 'lucide-react';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { useAuth } from '../../context/AuthContext';
import { ApiError } from '../../lib/apiClient';
import { getDefaultRouteForRole, ROLE_LABELS, type UserRole } from '../../types/auth';

const DEV_COUNTRIES = [
  { code: 'BJ', name: 'Benin' },
  { code: 'DZ', name: 'Algeria' },
  { code: 'BF', name: 'Burkina Faso' },
  { code: 'CM', name: 'Cameroon' },
  { code: 'TD', name: 'Chad' },
  { code: 'CI', name: 'Ivory Coast' },
  { code: 'GN', name: 'Guinea' },
  { code: 'NE', name: 'Niger' },
  { code: 'SN', name: 'Senegal' },
  { code: 'TG', name: 'Togo' },
  { code: 'UG', name: 'Uganda' },
];

const DEV_ACTORS: { role: UserRole; label: string; isGlobal?: boolean }[] = [
  { role: 'HIGH_BOARD', label: ROLE_LABELS.HIGH_BOARD, isGlobal: true },
  { role: 'COUNTRY_MANAGER', label: ROLE_LABELS.COUNTRY_MANAGER },
  { role: 'COUNTRY_FINANCE', label: ROLE_LABELS.COUNTRY_FINANCE },
  { role: 'COUNTRY_HR', label: ROLE_LABELS.COUNTRY_HR },
  { role: 'SYSTEM_ADMIN', label: ROLE_LABELS.SYSTEM_ADMIN, isGlobal: true },
];

const loginSchema = z.object({
  email: z.string().email('Enter a valid email address.'),
  password: z.string().min(1, 'Password is required.'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export function LoginPage() {
  const { login, verifyMfa, devQuickLogin } = useAuth();
  const navigate = useNavigate();
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [mfaChallengeToken, setMfaChallengeToken] = useState<string | null>(null);
  const [mfaCode, setMfaCode] = useState('');
  const [isSubmittingMfa, setIsSubmittingMfa] = useState(false);
  const [devCountry, setDevCountry] = useState('BJ');
  const [devRoleLoading, setDevRoleLoading] = useState<UserRole | null>(null);

  const handleDevQuickLogin = async (role: UserRole) => {
    setErrorMessage(null);
    setDevRoleLoading(role);
    try {
      const res = await devQuickLogin(role, devCountry);
      if (res.user) {
        navigate(getDefaultRouteForRole(res.user.role));
      }
    } catch (err) {
      setErrorMessage(err instanceof ApiError ? err.detail : 'Dev quick login failed.');
    } finally {
      setDevRoleLoading(null);
    }
  };

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
  });

  const onSubmit = async (values: LoginFormValues) => {
    setErrorMessage(null);
    try {
      const res = await login(values.email, values.password);
      if (res.requiresMfa && res.mfaChallengeToken) {
        setMfaChallengeToken(res.mfaChallengeToken);
        return;
      }
      if (res.user) {
        if (res.mustChangePassword || res.requiresMfaSetup) {
          navigate('/profile');
        } else {
          navigate(getDefaultRouteForRole(res.user.role));
        }
      }
    } catch (err) {
      setErrorMessage(err instanceof ApiError ? err.detail : 'Unable to sign in.');
    }
  };

  const handleMfaSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!mfaChallengeToken || !mfaCode.trim()) return;
    setErrorMessage(null);
    setIsSubmittingMfa(true);
    try {
      const res = await verifyMfa(mfaChallengeToken, mfaCode.trim());
      if (res.user) {
        navigate(getDefaultRouteForRole(res.user.role));
      }
    } catch (err) {
      setErrorMessage(err instanceof ApiError ? err.detail : 'Invalid verification code.');
    } finally {
      setIsSubmittingMfa(false);
    }
  };

  return (
    <main className="relative flex min-h-screen items-center justify-center overflow-hidden bg-gradient-to-br from-slate-950 via-slate-900 to-indigo-950 px-4 py-12">
      <div className="pointer-events-none absolute -top-40 left-1/2 h-96 w-96 -translate-x-1/2 rounded-full bg-indigo-500/20 blur-3xl" />
      <div className="relative w-full max-w-md rounded-2xl border border-white/15 bg-white/95 p-8 shadow-2xl shadow-slate-950/50 backdrop-blur">
        <div className="mb-6 flex items-center gap-3.5">
          <img
            src="/hammer-logo.png"
            alt="Hammer Group"
            className="h-12 w-12 shrink-0 rounded-full bg-white object-contain p-0.5 shadow-md ring-1 ring-slate-200"
          />
          <div>
            <h1 className="text-xl font-bold tracking-tight text-slate-900">
              Hammer Group Budgeting
            </h1>
            <p className="text-xs font-medium text-slate-500">
              Sign in to your enterprise workspace
            </p>
          </div>
        </div>

        {errorMessage && (
          <div
            role="alert"
            className="mb-4 flex items-start gap-2 rounded-lg border border-rose-200 bg-rose-50 p-3 text-sm text-rose-700"
          >
            <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
            <span>{errorMessage}</span>
          </div>
        )}

        {mfaChallengeToken ? (
          <form onSubmit={handleMfaSubmit} className="space-y-4">
            <div>
              <label htmlFor="mfa-code" className="block text-sm font-medium text-slate-700">
                Authenticator or Recovery Code
              </label>
              <input
                id="mfa-code"
                type="text"
                autoComplete="one-time-code"
                value={mfaCode}
                onChange={(e) => setMfaCode(e.target.value)}
                placeholder="123456"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
              />
            </div>
            <button
              type="submit"
              disabled={isSubmittingMfa}
              className="flex w-full items-center justify-center gap-2 rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-medium text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              <KeyRound className="h-4 w-4" aria-hidden="true" />
              <span>{isSubmittingMfa ? 'Verifying...' : 'Verify MFA Code'}</span>
            </button>
          </form>
        ) : (
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
            <div>
              <label htmlFor="login-email" className="block text-sm font-medium text-slate-700">
                Work Email
              </label>
              <input
                id="login-email"
                type="email"
                autoComplete="email"
                {...register('email')}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
              />
              {errors.email && <p className="mt-1 text-xs text-rose-600">{errors.email.message}</p>}
            </div>

            <div>
              <label htmlFor="login-password" className="block text-sm font-medium text-slate-700">
                Password
              </label>
              <input
                id="login-password"
                type="password"
                autoComplete="current-password"
                {...register('password')}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500"
              />
              {errors.password && (
                <p className="mt-1 text-xs text-rose-600">{errors.password.message}</p>
              )}
            </div>

            <div className="flex items-center justify-end">
              <Link
                to="/forgot-password"
                className="text-xs font-medium text-indigo-600 hover:text-indigo-700"
              >
                Forgot or set invited password?
              </Link>
            </div>

            <button
              type="submit"
              disabled={isSubmitting}
              className="flex w-full items-center justify-center gap-2 rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-medium text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              <Lock className="h-4 w-4" aria-hidden="true" />
              <span>{isSubmitting ? 'Signing in...' : 'Sign In'}</span>
            </button>
          </form>
        )}

        {import.meta.env.DEV && !mfaChallengeToken && (
          <div className="mt-6 border-t border-slate-200 pt-5">
            <div className="mb-2.5 flex items-center justify-between gap-2">
              <p className="text-xs font-semibold uppercase tracking-wide text-amber-700">
                Dev Quick Login (Dev Only)
              </p>
              <select
                aria-label="Dev Quick Login Country"
                value={devCountry}
                onChange={(e) => setDevCountry(e.target.value)}
                className="rounded border border-amber-300 bg-amber-50 px-2 py-1 text-xs font-medium text-amber-900"
              >
                {DEV_COUNTRIES.map((c) => (
                  <option key={c.code} value={c.code}>
                    {c.code} — {c.name}
                  </option>
                ))}
              </select>
            </div>
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
              {DEV_ACTORS.map((actor) => (
                <button
                  key={actor.role}
                  type="button"
                  disabled={devRoleLoading !== null}
                  onClick={() => void handleDevQuickLogin(actor.role)}
                  className="flex items-center justify-between rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-left text-xs font-medium text-amber-900 hover:bg-amber-100 disabled:opacity-50"
                >
                  <span>{devRoleLoading === actor.role ? 'Signing in...' : actor.label}</span>
                  <span className="rounded bg-white px-1.5 py-0.5 text-[10px] text-amber-800">
                    {actor.isGlobal ? 'Global' : devCountry}
                  </span>
                </button>
              ))}
            </div>
          </div>
        )}
      </div>
    </main>
  );
}
