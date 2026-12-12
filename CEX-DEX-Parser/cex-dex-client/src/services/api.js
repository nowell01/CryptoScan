export const BASE = import.meta.env.VITE_API_BASE_URL ?? 'https://api.cryptoscan.tech';

export async function fetchPrices() {
    const res = await fetch(`${BASE}/api/prices`);
    if (!res.ok) throw new Error('No price data available');
    return res.json();
}

export async function fetchPriceBySymbol(symbol) {
    const res = await fetch(`${BASE}/api/prices/${encodeURIComponent(symbol)}`);
    if (res.status === 404) throw new Error(`${symbol} is not a tracked pair`);
    if (res.status === 503) throw new Error('Prices are warming up. Try again shortly.');
    if (!res.ok) throw new Error(`Could not fetch prices for ${symbol}`);
    return res.json();
}

export async function fetchAlertHistory() {
    const res = await fetch(`${BASE}/api/alerts/history`);
    if (!res.ok) throw new Error('No alert history');
    return res.json();
}

export async function fetchAiSummary(hours = 24) {
    const res = await fetch(`${BASE}/api/insights/summary?hours=${hours}`);
    if (res.status === 429) throw new Error('Too many requests. Try again in a minute.');
    if (!res.ok) throw new Error('AI summary is unavailable right now.');
    return res.json();
}
