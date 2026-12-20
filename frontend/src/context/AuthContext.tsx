import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { apiRequest, setAccessToken, tryRefreshToken } from '../lib/apiClient';
import type { CurrentUser, LoginResponse, UserRole } from '../types/auth';

interface AuthContextValue {
  user: CurrentUser | null;
  isLoading: boolean;
  login: (email: string, password: string) => Promise<LoginResponse>;
  verifyMfa: (challengeToken: string, code: string) => Promise<LoginResponse>;
  devQuickLogin: (role: UserRole, countryCode?: string) => Promise<LoginResponse>;
  logout: () => Promise<void>;
  logoutAll: () => Promise<void>;
  refreshUser: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [isLoading, setIsLoading] = useState(true);

  const refreshUser = useCallback(async () => {
    try {
      const me = await apiRequest<CurrentUser>('/api/v1/auth/me');
      setUser(me);
    } catch {
      setUser(null);
    }
  }, []);

  useEffect(() => {
    let active = true;
    (async () => {
      const token = await tryRefreshToken();
      if (token && active) {
        await refreshUser();
      }
      if (active) {
        setIsLoading(false);
      }
    })();
    return () => {
      active = false;
    };
  }, [refreshUser]);

  const login = useCallback(async (email: string, password: string): Promise<LoginResponse> => {
    const res = await apiRequest<LoginResponse>(
      '/api/v1/auth/login',
      {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      },
      false,
    );

    if (res.accessToken && res.user) {
      setAccessToken(res.accessToken);
      setUser(res.user);
    }
    return res;
  }, []);

  const verifyMfa = useCallback(
    async (challengeToken: string, code: string): Promise<LoginResponse> => {
      const res = await apiRequest<LoginResponse>(
        '/api/v1/auth/mfa/verify',
        {
          method: 'POST',
          body: JSON.stringify({ challengeToken, code }),
        },
        false,
      );

      if (res.accessToken && res.user) {
        setAccessToken(res.accessToken);
        setUser(res.user);
      }
      return res;
    },
    [],
  );

  const devQuickLogin = useCallback(
    async (role: UserRole, countryCode = 'BJ'): Promise<LoginResponse> => {
      const res = await apiRequest<LoginResponse>(
        '/api/v1/auth/dev-quick-login',
        {
          method: 'POST',
          body: JSON.stringify({ role, countryCode }),
        },
        false,
      );

      if (res.accessToken && res.user) {
        setAccessToken(res.accessToken);
        setUser(res.user);
      }
      return res;
    },
    [],
  );

  const logout = useCallback(async () => {
    try {
      await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' }, false);
    } finally {
      setAccessToken(null);
      setUser(null);
    }
  }, []);

  const logoutAll = useCallback(async () => {
    try {
      await apiRequest<void>('/api/v1/auth/logout-all', { method: 'POST' });
    } finally {
      setAccessToken(null);
      setUser(null);
    }
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        isLoading,
        login,
        verifyMfa,
        devQuickLogin,
        logout,
        logoutAll,
        refreshUser,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth must be used inside AuthProvider.');
  }
  return ctx;
}
