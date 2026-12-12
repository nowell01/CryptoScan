import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr';
import { BASE } from './api';

export function createHubConnection() {
    return new HubConnectionBuilder()
        .withUrl(`${BASE}/hubs/alerts`, {
            skipNegotiation: true,
            transport: HttpTransportType.WebSockets,
            withCredentials: false,
        })
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(LogLevel.Warning)
        //.configureLogging(LogLevel.Information)
        .build();
}