export type UserRole =
  | 'HIGH_BOARD'
  | 'COUNTRY_MANAGER'
  | 'COUNTRY_FINANCE'
  | 'COUNTRY_HR'
  | 'SYSTEM_ADMIN';

export type UserStatus = 'INVITED' | 'ACTIVE' | 'LOCKED' | 'DEACTIVATED';
export type AuthProvider = 'LOCAL' | 'ENTRA';

export const ROLE_LABELS: Record<UserRole, string> = {
  HIGH_BOARD: 'High Board',
  COUNTRY_MANAGER: 'Country Manager',
  COUNTRY_FINANCE: 'Country Finance',
  COUNTRY_HR: 'Country HR',
  SYSTEM_ADMIN: 'System Administrator',
};

export interface CurrentUser {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  countryCode: string | null;
  mfaEnabled: boolean;
  mfaEnforced: boolean;
  mustChangePassword: boolean;
  permissions: string[];
}

export interface LoginResponse {
  requiresMfa: boolean;
  requiresMfaSetup: boolean;
  mustChangePassword: boolean;
  mfaChallengeToken: string | null;
  accessToken: string | null;
  expiresAtUtc: string | null;
  user: CurrentUser | null;
}

export interface MfaSetupResponse {
  base32Secret: string;
  otpAuthUri: string;
}

export interface SessionItem {
  id: string;
  ipAddress: string | null;
  userAgent: string | null;
  issuedAtUtc: string;
  lastActivityAtUtc: string;
  expiresAtUtc: string;
  isCurrent: boolean;
}

export interface UserSummary {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  countryCode: string | null;
  status: UserStatus;
  authProvider: AuthProvider;
  mfaEnabled: boolean;
  mfaEnforced: boolean;
  lastLoginAtUtc: string | null;
  createdAtUtc: string;
  rowVersionBase64: string;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface UserKpiSummary {
  total: number;
  active: number;
  invited: number;
  locked: number;
  deactivated: number;
  byRole: Record<string, number>;
  byCountry: Record<string, number>;
  countriesMissingManager: string[];
}

export interface CountryStaffingRow {
  countryCode: string;
  countryName: string;
  managerCount: number;
  financeCount: number;
  hrCount: number;
  activeManagerId: string | null;
  activeManagerName: string | null;
}

export interface UserAuditItem {
  id: string;
  timestampUtc: string;
  actorName: string;
  actorRole: string | null;
  action: string;
  details: string;
}

export interface UserDetail {
  user: UserSummary;
  activeSessions: SessionItem[];
  auditHistory: UserAuditItem[];
}

export interface ReferenceCountry {
  countryCode: string;
  name: string;
  currencyCode: string;
  currencyDecimals: number;
  isActive: boolean;
}

export function getDefaultRouteForRole(role: UserRole): string {
  switch (role) {
    case 'HIGH_BOARD':
      return '/board';
    case 'COUNTRY_MANAGER':
      return '/manager';
    case 'COUNTRY_FINANCE':
      return '/finance';
    case 'COUNTRY_HR':
      return '/hr/staff';
    case 'SYSTEM_ADMIN':
      return '/admin';
  }
}
