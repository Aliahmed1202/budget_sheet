import { useQuery } from '@tanstack/react-query';
import { ShieldCheck, Building2, Database } from 'lucide-react';
import { Route, Routes } from 'react-router-dom';

interface HealthResponse {
  status: string;
  timestampUtc?: string;
}

async function fetchLiveHealth(): Promise<HealthResponse> {
  const response = await fetch('/health/live');
  if (!response.ok) {
    throw new Error('API health check unavailable');
  }
  return (await response.json()) as HealthResponse;
}

function PlatformStatusPage() {
  const healthQuery = useQuery({
    queryKey: ['health', 'live'],
    queryFn: fetchLiveHealth,
  });

  return (
    <main className="min-h-screen bg-slate-50 px-6 py-12">
      <div className="mx-auto max-w-4xl space-y-6">
        <header className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm">
          <div className="flex items-center gap-3">
            <Building2 className="h-8 w-8 text-indigo-600" aria-hidden="true" />
            <div>
              <h1 className="text-2xl font-semibold text-slate-900">
                Hammer Group Enterprise Budgeting &amp; Financial Performance
              </h1>
              <p className="text-sm text-slate-600">
                Production v1 Platform — Multi-Country Forecasting, Monthly Close &amp; Governance
              </p>
            </div>
          </div>
        </header>

        <section
          aria-label="System Status"
          className="grid gap-4 sm:grid-cols-2"
        >
          <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex items-center gap-2 text-sm font-medium text-slate-700">
              <ShieldCheck className="h-5 w-5 text-emerald-600" aria-hidden="true" />
              <span>API Connectivity</span>
            </div>
            <p className="mt-2 text-lg font-semibold text-slate-900">
              {healthQuery.isLoading && 'Checking API status...'}
              {healthQuery.isError && 'API Offline (start backend to connect)'}
              {healthQuery.isSuccess && `Status: ${healthQuery.data.status}`}
            </p>
          </div>

          <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex items-center gap-2 text-sm font-medium text-slate-700">
              <Database className="h-5 w-5 text-indigo-600" aria-hidden="true" />
              <span>Scope &amp; Precision</span>
            </div>
            <p className="mt-2 text-sm text-slate-600">
              11 Operating Countries &bull; 51 QB Accounts &bull; 29-Item Rate Card &bull; SQL Server 2019
            </p>
          </div>
        </section>
      </div>
    </main>
  );
}

export function App() {
  return (
    <Routes>
      <Route path="*" element={<PlatformStatusPage />} />
    </Routes>
  );
}
