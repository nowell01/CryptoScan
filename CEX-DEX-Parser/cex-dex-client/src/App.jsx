import { Suspense, lazy, useEffect } from 'react';
import Welcome from './components/Welcome';
import { DASHBOARD, usePath } from './router';
import './App.css';

// Loaded on demand, so the welcome page does not download SignalR.
const DashboardView = lazy(() => import('./components/DashboardView'));

export default function App() {
  const isDashboard = usePath() === DASHBOARD;

  useEffect(() => {
    document.title = isDashboard ? 'CryptoScan · Dashboard' : 'CryptoScan · Liquidity Watchdog';
  }, [isDashboard]);

  return (
    <div className="app-shell">
      {isDashboard ? <Suspense fallback={null}><DashboardView /></Suspense> : <Welcome />}
    </div>
  );
}
