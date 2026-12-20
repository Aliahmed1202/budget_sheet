import { useQuery } from '@tanstack/react-query';
import {
  BarChart3,
  CheckSquare,
  FileSpreadsheet,
  GitPullRequest,
  LayoutDashboard,
  LogOut,
  Settings,
  Shield,
  UserCheck,
  Users,
  Wallet,
} from 'lucide-react';
import type { ReactNode } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { apiRequest } from '../../lib/apiClient';
import { ROLE_LABELS, type UserRole } from '../../types/auth';

interface NavItem {
  label: string;
  to: string;
  icon: ReactNode;
  roles: UserRole[];
}

const NAV_ITEMS: NavItem[] = [
  {
    label: 'Portfolio Dashboard',
    to: '/board',
    icon: <LayoutDashboard className="h-4 w-4" aria-hidden="true" />,
    roles: ['HIGH_BOARD'],
  },
  {
    label: 'Approvals Queue',
    to: '/board/approvals',
    icon: <CheckSquare className="h-4 w-4" aria-hidden="true" />,
    roles: ['HIGH_BOARD'],
  },
  {
    label: 'Country Overview',
    to: '/manager',
    icon: <LayoutDashboard className="h-4 w-4" aria-hidden="true" />,
    roles: ['COUNTRY_MANAGER'],
  },
  {
    label: 'Monthly Close',
    to: '/finance',
    icon: <Wallet className="h-4 w-4" aria-hidden="true" />,
    roles: ['COUNTRY_FINANCE'],
  },
  {
    label: 'Forecast Builder',
    to: '/manager/forecast',
    icon: <FileSpreadsheet className="h-4 w-4" aria-hidden="true" />,
    roles: ['HIGH_BOARD', 'COUNTRY_MANAGER', 'COUNTRY_FINANCE'],
  },
  {
    label: 'Change Requests',
    to: '/manager/changes',
    icon: <GitPullRequest className="h-4 w-4" aria-hidden="true" />,
    roles: ['COUNTRY_MANAGER'],
  },
  {
    label: 'Staff & Salaries',
    to: '/hr/staff',
    icon: <UserCheck className="h-4 w-4" aria-hidden="true" />,
    roles: ['COUNTRY_HR'],
  },
  {
    label: 'Financial Analysis',
    to: '/analysis',
    icon: <BarChart3 className="h-4 w-4" aria-hidden="true" />,
    roles: ['HIGH_BOARD', 'COUNTRY_MANAGER', 'COUNTRY_FINANCE'],
  },
  {
    label: 'User Management',
    to: '/users',
    icon: <Users className="h-4 w-4" aria-hidden="true" />,
    roles: ['SYSTEM_ADMIN', 'COUNTRY_MANAGER'],
  },
  {
    label: 'System Admin',
    to: '/admin',
    icon: <Settings className="h-4 w-4" aria-hidden="true" />,
    roles: ['SYSTEM_ADMIN'],
  },
];

export function AppShell({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();

  const { data: financeAccess } = useQuery({
    queryKey: ['finance-forecast-access', user?.countryCode ?? ''],
    enabled: user?.role === 'COUNTRY_FINANCE',
    staleTime: 15_000,
    queryFn: () =>
      apiRequest<{ hasAccess: boolean }>('/api/v1/forecasts/finance-access?fiscalYear=2026'),
  });

  if (!user) {
    return null;
  }

  const visibleNav = NAV_ITEMS.filter((item) => {
    if (!item.roles.includes(user.role)) return false;
    if (user.role === 'COUNTRY_FINANCE' && item.to === '/manager/forecast') {
      return Boolean(financeAccess?.hasAccess);
    }
    return true;
  });

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const initials = user.fullName
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((n) => n[0]?.toUpperCase() ?? '')
    .join('') || 'U';

  return (
    <div className="flex min-h-screen bg-slate-50/80 text-slate-900">
      <aside className="flex w-64 shrink-0 flex-col border-r border-slate-800 bg-slate-950 text-slate-300">
        <div className="flex h-16 items-center gap-3 border-b border-slate-800/80 px-5">
          <img
            src="/hammer-logo.png"
            alt="Hammer Group"
            className="h-10 w-10 shrink-0 rounded-full bg-white object-contain p-0.5 shadow-md ring-1 ring-white/20"
          />
          <div className="min-w-0">
            <p className="truncate text-sm font-semibold tracking-tight text-white">Hammer Group</p>
            <p className="truncate text-[11px] font-medium text-slate-400">
              Enterprise Budgeting
            </p>
          </div>
        </div>

        <nav aria-label="Main navigation" className="flex-1 space-y-1 p-3">
          {visibleNav.map((item) => {
            const isActive = location.pathname === item.to;
            return (
              <Link
                key={item.to}
                to={item.to}
                className={`flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm font-medium transition-all ${
                  isActive
                    ? 'bg-indigo-500/15 text-white shadow-sm ring-1 ring-indigo-400/30'
                    : 'text-slate-400 hover:bg-slate-900 hover:text-slate-100'
                }`}
              >
                <span className={isActive ? 'text-indigo-400' : 'text-slate-500'}>
                  {item.icon}
                </span>
                <span>{item.label}</span>
              </Link>
            );
          })}
        </nav>

        <div className="border-t border-slate-800/80 p-3">
          <Link
            to="/profile"
            className="flex items-center gap-2.5 rounded-lg px-2.5 py-2 transition hover:bg-slate-900"
          >
            <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-indigo-500/20 text-xs font-semibold text-indigo-300 ring-1 ring-indigo-400/30">
              {initials}
            </div>
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold text-slate-100">{user.fullName}</p>
              <p className="truncate text-[11px] text-slate-400">{ROLE_LABELS[user.role]}</p>
            </div>
          </Link>
        </div>
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex h-16 items-center justify-between border-b border-slate-200/80 bg-white/85 px-6 backdrop-blur-md">
          <div className="flex items-center gap-2.5">
            <span className="inline-flex items-center rounded-full bg-indigo-50 px-3 py-1 text-xs font-semibold text-indigo-700 ring-1 ring-indigo-200/70">
              {ROLE_LABELS[user.role]}
            </span>
            {user.countryCode ? (
              <span className="inline-flex items-center rounded-full bg-slate-100 px-3 py-1 text-xs font-medium text-slate-700 ring-1 ring-slate-200/70">
                Country: {user.countryCode}
              </span>
            ) : (
              <span className="inline-flex items-center rounded-full bg-emerald-50 px-3 py-1 text-xs font-medium text-emerald-700 ring-1 ring-emerald-200/70">
                Global Scope
              </span>
            )}
          </div>

          <div className="flex items-center gap-3">
            <Link
              to="/profile"
              className="flex items-center gap-2 rounded-lg px-2.5 py-1.5 text-sm font-medium text-slate-700 transition hover:bg-slate-100"
            >
              <Shield className="h-4 w-4 text-slate-500" aria-hidden="true" />
              <span>{user.fullName}</span>
            </Link>
            <button
              type="button"
              onClick={handleLogout}
              className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 shadow-xs transition hover:bg-slate-50"
            >
              <LogOut className="h-4 w-4" aria-hidden="true" />
              <span>Sign Out</span>
            </button>
          </div>
        </header>

        <main className="flex-1 p-6">{children}</main>
      </div>
    </div>
  );
}
