import { Navigate, Route, Routes } from 'react-router-dom';
import { ProtectedRoute } from './components/auth/ProtectedRoute';
import { AppShell } from './components/layout/AppShell';
import { AuthProvider, useAuth } from './context/AuthContext';
import { SystemAdminPage } from './pages/admin/SystemAdminPage';
import { FinancialAnalysisPage } from './pages/analysis/FinancialAnalysisPage';
import { LoginPage } from './pages/auth/LoginPage';
import { ProfilePage } from './pages/auth/ProfilePage';
import { ForgotPasswordPage, ResetPasswordPage } from './pages/auth/ResetPasswordPage';
import { BoardApprovalsPage } from './pages/board/BoardApprovalsPage';
import { HighBoardDashboardPage } from './pages/board/HighBoardDashboardPage';
import { MonthlyCloseWorkbenchPage } from './pages/finance/MonthlyCloseWorkbenchPage';
import { HrStaffPage } from './pages/hr/HrStaffPage';
import { ChangeRequestsPage } from './pages/manager/ChangeRequestsPage';
import { CountryManagerDashboardPage } from './pages/manager/CountryManagerDashboardPage';
import { ForecastBuilderPage } from './pages/manager/ForecastBuilderPage';
import { UsersPage } from './pages/users/UsersPage';
import { getDefaultRouteForRole } from './types/auth';

function RootRedirect() {
  const { user, isLoading } = useAuth();
  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center text-sm text-slate-600">
        Loading...
      </div>
    );
  }
  return <Navigate to={user ? getDefaultRouteForRole(user.role) : '/login'} replace />;
}

export function App() {
  return (
    <AuthProvider>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/reset-password" element={<ResetPasswordPage />} />

        <Route
          path="/profile"
          element={
            <ProtectedRoute>
              <AppShell>
                <ProfilePage />
              </AppShell>
            </ProtectedRoute>
          }
        />

        <Route
          path="/users"
          element={
            <ProtectedRoute allowedRoles={['SYSTEM_ADMIN', 'COUNTRY_MANAGER']}>
              <AppShell>
                <UsersPage />
              </AppShell>
            </ProtectedRoute>
          }
        />

        <Route
          path="/board"
          element={
            <ProtectedRoute allowedRoles={['HIGH_BOARD']}>
              <AppShell>
                <HighBoardDashboardPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/board/approvals"
          element={
            <ProtectedRoute allowedRoles={['HIGH_BOARD']}>
              <AppShell>
                <BoardApprovalsPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager"
          element={
            <ProtectedRoute allowedRoles={['COUNTRY_MANAGER']}>
              <AppShell>
                <CountryManagerDashboardPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/forecast"
          element={
            <ProtectedRoute allowedRoles={['COUNTRY_MANAGER', 'COUNTRY_FINANCE', 'HIGH_BOARD']}>
              <AppShell>
                <ForecastBuilderPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/changes"
          element={
            <ProtectedRoute allowedRoles={['COUNTRY_MANAGER']}>
              <AppShell>
                <ChangeRequestsPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/finance"
          element={
            <ProtectedRoute allowedRoles={['COUNTRY_FINANCE']}>
              <AppShell>
                <MonthlyCloseWorkbenchPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/hr/staff"
          element={
            <ProtectedRoute allowedRoles={['COUNTRY_HR']}>
              <AppShell>
                <HrStaffPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/analysis"
          element={
            <ProtectedRoute allowedRoles={['HIGH_BOARD', 'COUNTRY_MANAGER', 'COUNTRY_FINANCE']}>
              <AppShell>
                <FinancialAnalysisPage />
              </AppShell>
            </ProtectedRoute>
          }
        />
        <Route
          path="/admin"
          element={
            <ProtectedRoute allowedRoles={['SYSTEM_ADMIN']}>
              <AppShell>
                <SystemAdminPage />
              </AppShell>
            </ProtectedRoute>
          }
        />

        <Route path="*" element={<RootRedirect />} />
      </Routes>
    </AuthProvider>
  );
}
