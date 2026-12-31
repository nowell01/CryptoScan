import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr';
import { BASE } from './api';

const RETRY_DELAYS = [0, 2000, 5000, 10000];

export function createHubConnection() {
    return new HubConnectionBuilder()
        .withUrl(`${BASE}/hubs/alerts`, {
            skipNegotiation: true,
            transport: HttpTransportType.WebSockets,
            withCredentials: false,
        })
        // Never give up: after the first few tries, retry every 30 s
        .withAutomaticReconnect({
            nextRetryDelayInMilliseconds: ({ previousRetryCount }) => RETRY_DELAYS[previousRetryCount] ?? 30_000,
        })
        .configureLogging(LogLevel.Warning)
        .build();
}

// withAutomaticReconnect only covers a connection that was open once, so the first start needs its own retry.
// Returns a function that stops everything.
export function startHubConnection(conn) {
    let stopped = false;
    let timer;

    const start = () => conn.start().catch(() => {
        if (!stopped) timer = setTimeout(start, 10_000);
    });
    // wait one tick, so StrictMode's test mount is cancelled before it connects
    timer = setTimeout(start, 0);

    return () => {
        stopped = true;
        clearTimeout(timer);
        conn.stop();
    };
}