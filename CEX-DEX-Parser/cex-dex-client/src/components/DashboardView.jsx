import { fetchPrices, fetchAlertHistory } from '../services/api';
import Header from './Header';
import Dashboard from './Dashboard';
import AlertsSidebar from './AlertsSidebar';
import AiSummaryPanel from './AiSummaryPanel';
import { useState, useEffect, useCallback, useRef } from 'react';
import { createHubConnection, startHubConnection } from '../services/signalr';

const PUSH_TIMEOUT_MS = 45_000;   // three missed 15 s pushes = the socket is not working

const MAX_ALERTS = 200;

export default function DashboardView() {
  const [pairs, setPairs] = useState([]);
  const [alerts, setAlerts] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [lastUpdated, setLastUpdated] = useState(null);
    const [refreshing, setRefreshing] = useState(false);
    const lastPushAt = useRef(0);

  const loadPrices = useCallback(async (manual = false) => {
    if (manual) setRefreshing(true);
    try {
      setError(null);
      const data = await fetchPrices();
      setPairs(data);
      setLastUpdated(new Date());
    } catch {
      setError(import.meta.env.DEV
        ? 'Unable to reach the API. Make sure the .NET server is running on port 5258.'
        : 'Live prices are temporarily unavailable. Retrying automatically…');
    } finally {
      setLoading(false);
      if (manual) setRefreshing(false);
    }
  }, []);

  const loadAlerts = useCallback(async () => {
    try {
      const data = await fetchAlertHistory();
      setAlerts(data.slice(0, MAX_ALERTS));
    } catch {
      /* empty history is fine */
    }
  }, []);

    useEffect(() => {
        loadPrices();
        loadAlerts();
        // Fallback only: poll when the socket has gone quiet
        const iv = setInterval(() => {
            if (Date.now() - lastPushAt.current > PUSH_TIMEOUT_MS) loadPrices();
        }, 30_000);
        return () => clearInterval(iv);
    }, [loadPrices, loadAlerts]);

    useEffect(() => {
        const conn = createHubConnection();

        conn.on('PricesUpdated', (data) => {
            lastPushAt.current = Date.now();
            setPairs(data);
            setLastUpdated(new Date());
            setError(null);
            setLoading(false);
        });

        conn.on('AlertTriggered', (alert) => {
            setAlerts(prev => [alert, ...prev].slice(0, MAX_ALERTS));
        });

        return startHubConnection(conn);
    }, []);
  return (
    <>
      <Header
        lastUpdated={lastUpdated}
        refreshing={refreshing}
        onRefresh={() => loadPrices(true)}
      />
      <AiSummaryPanel />
      <div className="app-body">
        <Dashboard
          pairs={pairs}
          loading={loading}
          error={error}
          onRefresh={() => loadPrices(true)}
        />
        <AlertsSidebar alerts={alerts} />
      </div>
    </>
  );
}
