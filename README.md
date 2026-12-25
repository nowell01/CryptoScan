<div align="center">

# 📡 CryptoScan

### Real-time CEX ↔ DEX arbitrage monitoring and token liquidity watchdog

Live spreads across **7 exchanges** · Instant alerts over **WebSockets & Telegram** · **AI-written** market summaries · Order-book **KPI monitoring**

<br/>

[![Live App](https://img.shields.io/badge/Live_App-cryptoscan.tech-9B30FF?style=for-the-badge&logo=vercel&logoColor=white)](https://cryptoscan.tech)
[![API](https://img.shields.io/badge/API-api.cryptoscan.tech-E040FB?style=for-the-badge&logo=microsoftazure&logoColor=white)](https://api.cryptoscan.tech/health/live)
[![Telegram Bot](https://img.shields.io/badge/Alerts-Telegram_Bot-26A5E4?style=for-the-badge&logo=telegram&logoColor=white)](https://t.me/Ggrizzlybot?start=1)

![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL_18-4169E1?style=flat-square&logo=postgresql&logoColor=white)
![React](https://img.shields.io/badge/React_18-20232A?style=flat-square&logo=react&logoColor=61DAFB)
![Vite](https://img.shields.io/badge/Vite-646CFF?style=flat-square&logo=vite&logoColor=white)
![SignalR](https://img.shields.io/badge/SignalR-WebSockets-0078D4?style=flat-square)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=flat-square&logo=docker&logoColor=white)
![Azure](https://img.shields.io/badge/Azure_Container_Apps-0078D4?style=flat-square&logo=microsoftazure&logoColor=white)
![GitHub Actions](https://img.shields.io/badge/CI%2FCD-GitHub_Actions-2088FF?style=flat-square&logo=githubactions&logoColor=white)
![License](https://img.shields.io/badge/License-Proprietary-555555?style=flat-square)

<br/>

[Overview](#-overview) •
[Features](#-key-features) •
[Architecture](#-architecture) •
[Tech Stack](#-tech-stack) •
[API](#-api-reference) •
[Getting Started](#-getting-started) •
[Deployment](#-deployment) •
[Roadmap](#-roadmap) •
[Contact](#-contact)

</div>

---

## 🔭 Overview

**CryptoScan** is a full-stack, production-deployed platform that watches crypto markets in real time. It has two parts:

| | Module | What it does |
|---|---|---|
| ⚡ | **Arbitrage Scanner** | Compares prices for **24 trading pairs** across **5 centralized** and **2 decentralized** exchanges every **30 seconds**, flags spreads of **3% or more**, and pushes alerts to the dashboard and Telegram. |
| 🛡️ | **Liquidity Watchdog** | Streams live **order books** (Gate, MEXC) for a watchlist of tokens, samples spread and depth **every second**, scores them against per-pair **KPI targets**, opens/closes **breaches**, and produces **weekly HTML reports** with an AI-written summary. |

Price and alert history live in **PostgreSQL**. An LLM (Groq, OpenAI-compatible API) turns raw alert data into short, plain-language insights.

> [!NOTE]
> AI summaries and alerts are informational only and are **not trading advice**.

---

## ✨ Key Features

<table>
<tr>
<td width="50%" valign="top">

#### ⚡ Real-time price monitoring
- 7 exchanges polled in parallel every **30 s** into an in-memory `PriceCache`
- `GET /api/prices` answers in **~20–50 ms** (was 2–9 s)
- **Fault isolation:** each exchange call is wrapped in `SafeGet`, so one failing exchange never drops a symbol or a cycle
- Invalid prices (null, zero, negative) are ignored before spreads are computed

</td>
<td width="50%" valign="top">

#### 🎯 Arbitrage detection
- Alert fires when a pair's spread reaches **3%**
- Spread % measured against the lowest valid price, min. 2 exchanges
- Snapshot + alert check every **5 minutes**
- Each alert records low/high exchange, prices and spread %

</td>
</tr>
<tr>
<td valign="top">

#### 🥞 Verified DEX prices
- PancakeSwap quotes at a realistic **$500** trade size with pinned BEP-20 contracts
- **Round-trip check:** < 97% returned → rejected
- **Price-impact check:** > 1% impact on either leg → rejected
- Rejected prices are logged as `UNTRUSTED` with the reason

</td>
<td valign="top">

#### 🤖 AI alert summaries
- Aggregated alert digests (not raw rows) sent to an LLM via Groq
- Headline, activity level, per-pair highlights and warnings
- Cached and rate-limited per IP to stay within free-tier limits
- Default model: `openai/gpt-oss-120b`

</td>
</tr>
<tr>
<td valign="top">

#### 🛡️ Liquidity Watchdog
- WebSocket order-book feeds for **Gate** and **MEXC** (protobuf), with snapshot + diff resync
- Per-second samples of spread at a target order size and depth within a ±% band
- **Breach rules:** opens after 10 failing minutes, closes after 3 healthy ones
- Private Telegram alerts and **weekly HTML KPI reports** (coverage, uptime, worst hours)

</td>
<td valign="top">

#### 📲 Telegram notifications
- Subscribe by sending `/start` to the bot
- Webhook registered automatically on startup with a secret token
- Duplicate `/start` ignored atomically (`INSERT … ON CONFLICT DO NOTHING`)
- Broadcast to all subscribers with a per-symbol **4-minute cooldown**

</td>
</tr>
<tr>
<td valign="top">

#### 🖥️ Live dashboard
- Homepage pitching the Liquidity Watchdog to token teams, with contacts to request a pilot
- Alerts streamed over **SignalR WebSockets** (negotiation skipped)
- Highest/lowest exchange highlighted per pair; micro-priced tokens (SHIB, PEPE) formatted correctly
- AI Summary panel with time ranges (1H–14D), clear and collapse
- Responsive on mobile and desktop

</td>
<td valign="top">

#### 🔐 Security & reliability
- Security headers + HSTS on every API response, RFC 7807 errors (no stack traces)
- Strict CSP and security headers on the frontend (`vercel.json`)
- Per-IP rate limits: API, LLM and webhook buckets
- Admin-key protected Watchdog endpoints
- Liveness/readiness health checks, daily data retention job

</td>
</tr>
</table>

---

## 🏗️ Architecture

### Data flow

```mermaid
flowchart LR
    subgraph EX["🌐 Exchanges"]
        CEX["Binance · Coinbase · KuCoin<br/>Bybit · OKX"]
        DEX["PancakeSwap · Hyperliquid"]
    end

    EX --> PMS["PriceMonitorService<br/><i>every 30 s</i>"]
    PMS --> CACHE["PriceCache<br/>(in memory)"]
    CACHE --> API["GET /api/prices<br/>~20–50 ms"]

    PMS -- "every 5 min" --> HIST["IPriceHistoryStore"]
    PMS -- "every 5 min" --> DET["ArbitrageDetector<br/>spread ≥ 3%"]
    DET --> ALS["AlertService"]

    ALS --> HUB["SignalR Hub<br/>/hubs/alerts"]
    ALS --> TG["TelegramNotifier"]
    ALS --> LOG["IAlertLogStore"]

    HIST --> DB[("PostgreSQL")]
    LOG --> DB
    DB --> AI["AlertInsightsService"]
    AI --> LLM["🤖 Groq LLM"]

    HUB --> UI["React Dashboard"]
    API --> UI
```

### Liquidity Watchdog

```mermaid
flowchart LR
    GATE["Gate WS"] --> COL
    MEXC["MEXC WS<br/>(protobuf)"] --> COL
    COL["OrderBookCollectorService<br/>snapshot + diff sync"] --> REG["BookRegistry"]
    REG --> SAM["MinuteSamplerService<br/><i>1 sample / s</i>"]
    SAM --> MIN[("watchdog_minutes")]
    MIN --> BR["BreachAlertService<br/>10 min fail → open<br/>3 min ok → close"]
    BR --> BRDB[("watchdog_breaches")]
    BR --> PTG["🔒 Private Telegram chat"]
    MIN --> REP["WeeklyReportWorker<br/>KPI + AI summary"]
    REP --> PTG
```

### Deployment

```mermaid
flowchart LR
    GH["GitHub<br/>push to main"] --> GA["GitHub Actions<br/>restore · test · build · scan"]
    GA --> ACR["Azure Container<br/>Registry"]
    ACR --> ACA["Azure Container Apps<br/>CryptoScan API (Linux)<br/>/health/live · /health/ready"]
    ACA --> PG[("Azure Database for<br/>PostgreSQL Flexible Server")]
    VC["Vercel<br/>cryptoscan.tech"] -- "REST + SignalR" --> ACA
```

---

## 🧰 Tech Stack

<details open>
<summary><b>Backend</b> — <code>CEX-DEX-Parser/</code></summary>
<br/>

| Layer | Technology |
|-------|-----------|
| Runtime | .NET 10 (LTS) / ASP.NET Core |
| Database | PostgreSQL 18 (local) / Azure Database for PostgreSQL Flexible Server (production) |
| ORM / Migrations | Entity Framework Core 10 + Npgsql, snake_case naming (`EFCore.NamingConventions`) |
| Real-time | SignalR (`AlertHub`), WebSockets only |
| Background work | `BackgroundService`: price monitor, retention, order-book collectors, minute sampler, breach alerts, weekly reports |
| Market data | Exchange REST APIs, Gate & MEXC WebSocket depth feeds (MEXC via protobuf / `Grpc.Tools`) |
| Resilience | `Microsoft.Extensions.Http.Resilience`, per-IP rate limiting |
| Caching | `PriceCache` (prices), `IMemoryCache` (AI summaries) |
| AI | Groq (OpenAI-compatible `ILlmClient`) |
| Notifications | Telegram Bot API (`Telegram.Bot`) |
| API docs | Swagger (`Swashbuckle.AspNetCore`, Development only) |
| Testing | xUnit (`CEX-DEX-Parser.Tests/`) |
| Containerization | Docker (Linux image), `docker-compose.yml` for local setup |
| Hosting | Azure Container Apps + Azure Container Registry |
| CI/CD | GitHub Actions (PR checks + deploy on push to `main`) |

</details>

<details open>
<summary><b>Frontend</b> — <code>CEX-DEX-Parser/cex-dex-client/</code></summary>
<br/>

| Layer | Technology |
|-------|-----------|
| Framework | React 18 + Vite 5 |
| Real-time | `@microsoft/signalr` (WebSockets, negotiation skipped) |
| Icons | `react-icons` |
| Styling | Plain CSS with design tokens (CSS custom properties) |
| Hosting | Vercel, custom domain `cryptoscan.tech`, strict CSP |

</details>

---

## 🏦 Exchanges

| Exchange | Type | Price source | 24h volume |
|----------|:----:|--------------|------------|
| Binance | `CEX` | REST API | quote volume (USDT) |
| Coinbase | `CEX` | Exchange API `/products/{id}/ticker` (USDT market, USD fallback) | base volume × price |
| KuCoin | `CEX` | `/api/v1/market/stats` | `volValue` (USDT) |
| Bybit | `CEX` | `/v5/market/tickers` | `turnover24h` (USDT) |
| OKX | `CEX` | REST API | quote volume (USDT) |
| PancakeSwap | `DEX` · BSC | PancakeSwap Unified Swap API (`/v1/quote`) | DexScreener (sum of PancakeSwap pairs) |
| Hyperliquid | `DEX` · perps | Info API `metaAndAssetCtxs` | `dayNtlVlm` (USD notional) |

**Watchdog order-book venues:** Gate, MEXC.

### 📈 Monitored pairs (24)

Defined once in `TrackedPairs`:

`BTC` `ETH` `SOL` `XRP` `SUI` `DOGE` `ADA` `LTC` `AVAX` `GRAM` `AAVE` `ARB` `BNB` `STRK` `HYPE` `TRX` `PEPE` `LINK` `TRUMP` `SHIB` `XLM` `NEAR` `ZEC` `ENA` — all quoted in **USDT**.

Not every pair is listed on every exchange; a pair is compared across whichever exchanges return a valid price.

---

## 🔌 API Reference

| Method | Endpoint | Description |
|:------:|----------|-------------|
| `GET` | `/api/prices` | Current prices across all exchanges (cached, refreshed every 30 s; `X-Prices-Updated` header) |
| `GET` | `/api/prices/{symbol}` | Prices for one symbol |
| `GET` | `/api/alerts/history` | Historical arbitrage alerts |
| `GET` | `/api/insights/summary?hours={n}` | AI-generated summary of recent alerts |
| `GET` | `/api/watchlist` | Watched pairs and their KPI targets |
| `POST` | `/api/telegram/webhook` | Telegram bot webhook (secret-token protected) |
| `GET` | `/api/watchdog/health` 🔑 | Collector health: per-pair data over the last hour |
| `GET` | `/api/watchdog/pairs/{pairId}/summary` 🔑 | KPI summary and breaches for a watched pair |
| `GET` / `POST` | `/api/watchdog/tokens/{tokenId}/report` 🔑 | Weekly report preview (`GET`) or send to the private chat (`POST`) |
| `GET` | `/health/live` | Liveness probe |
| `GET` | `/health/ready` | Readiness probe (PostgreSQL) |
| `WS` | `/hubs/alerts` | SignalR hub, real-time alert stream |

🔑 = requires the `X-Admin-Key` header.

---

## 🗄️ Data Layer

| Table | Contents |
|-------|----------|
| `price_snapshots` | One row per symbol per saved scan: spread, spread %, highest/lowest exchange, captured time |
| `exchange_prices` | Per-exchange price and 24h volume per snapshot (FK → `price_snapshots`, cascade delete) |
| `alert_logs` | Fired arbitrage alerts |
| `telegram_subscribers` | Telegram chat IDs |
| `venues` · `tokens` · `pairs` · `kpi_targets` | Watchdog watchlist and per-pair KPI targets |
| `watchdog_minutes` | One row per watched pair per minute (samples, spread/depth within target) |
| `watchdog_breaches` | Opened/closed KPI breaches |
| `watchdog_reports` | Weekly report state (created/sent) |

<details>
<summary><b>Design notes</b></summary>
<br/>

- **Storage abstraction:** services depend on `IPriceHistoryStore`, `IAlertLogStore`, `IChatIdStore` and `IWatchlistStore`, not on the database directly.
- **Singleton-safe data access:** stores use `IDbContextFactory<AppDbContext>` with a short-lived context per operation, so they work inside singletons and background services.
- **Exact prices:** decimals map to unbounded `numeric`, so PEPE, SHIB and BTC are stored without rounding.
- **UTC everywhere:** timestamps are normalised to UTC (`timestamp with time zone`).
- **Migrations on startup** with `Database.MigrateAsync()` (single-replica deployment).
- **Retention:** price history kept for 90 days; alerts kept indefinitely.

</details>

---

## 🚀 Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 18+ (CI uses 24)
- [Docker](https://www.docker.com/) (for the compose setup)
- PostgreSQL 18 (only if not using Docker)
- A Telegram bot token from [@BotFather](https://t.me/BotFather) *(optional)*
- A Groq API key from [console.groq.com](https://console.groq.com) *(optional, for AI summaries)*

### ⚡ Quick start (Docker Compose)

```bash
# 1. Set POSTGRES_PASSWORD (and optionally Telegram__BotToken, Llm__ApiKey) in a .env file at the repo root
# 2. Start Postgres (host port 5433) + the API (port 8080, Swagger at /swagger)
docker compose up --build

# 3. Start the dashboard
cd CEX-DEX-Parser/cex-dex-client
npm install
npm run dev            # http://localhost:3000
```

Shut down and remove the database volume:

```bash
docker compose down -v
```

> [!IMPORTANT]
> Never set `Telegram__WebhookUrl` locally. Without it, local runs can't take over the production webhook.

<details>
<summary><b>🛠️ Manual setup (without Docker)</b></summary>

#### 1. Database

```sql
CREATE ROLE cryptoscan_app WITH LOGIN PASSWORD '<local-password>';
CREATE DATABASE cryptoscan OWNER cryptoscan_app;
```

#### 2. Secrets (never commit these)

```bash
cd CEX-DEX-Parser
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Db" "Host=localhost;Port=5432;Database=cryptoscan;Username=cryptoscan_app;Password=<local-password>"
dotnet user-secrets set "Telegram:BotToken" "<bot-token>"
dotnet user-secrets set "Llm:ApiKey" "<groq-api-key>"
```

Non-secret settings (exchange URLs, LLM model, retention, CORS) stay in `appsettings.json`.
`ExchangeApis:PancakeSwap` is the DexScreener client used for PancakeSwap **volume**; prices come from `https://swap.pancakeswap.com`.

#### 3. Migrations

The EF Core CLI is pinned in the repo:

```bash
dotnet tool restore
dotnet ef database update --project CEX-DEX-Parser
```

Migrations also run automatically on app startup.

#### 4. Run

```bash
dotnet run --project CEX-DEX-Parser                               # API
cd CEX-DEX-Parser/cex-dex-client && npm install && npm run dev    # Dashboard
```

The frontend reads the API base URL from `VITE_API_BASE_URL` (default `https://api.cryptoscan.tech`, see `src/services/api.js`).

#### 5. Run the API image alone

```bash
docker build -f CEX-DEX-Parser/Dockerfile -t cryptoscan-api .
docker run --rm -p 8080:8080 \
  -e ConnectionStrings__Db="Host=host.docker.internal;Port=5432;Database=cryptoscan;Username=cryptoscan_app;Password=<local-password>" \
  -e Telegram__BotToken="<bot-token>" \
  -e Llm__ApiKey="<groq-api-key>" \
  cryptoscan-api
```

</details>

<details>
<summary><b>🧬 Working with migrations</b></summary>

```bash
dotnet ef migrations add <Name> --project CEX-DEX-Parser          # after changing entities / AppDbContext
dotnet ef migrations has-pending-model-changes --project CEX-DEX-Parser
dotnet ef migrations script --project CEX-DEX-Parser              # review SQL before applying
```

Every model change needs a migration. The app refuses to start (`PendingModelChangesWarning`) if the model and migrations are out of sync. Applied migrations are never edited; fixes go in a new migration.

</details>

### 🧪 Tests

```bash
dotnet test
```

| Area | Covered |
|------|---------|
| Exchanges | PancakeSwap round-trip / price-impact rejection, missing routes, volume failures (fake HTTP) |
| Core | Spread calculation, 3% alert boundary, DTO mapping, symbol allowlist |
| AI & Telegram | Insights service, notifier cooldown, webhook secret validation |
| Security | API hardening headers and error responses |
| Watchdog | Order book + sync, feed parsing, minute accumulator, KPI calculator, breach rules, weekly reports, watchlist store, KPI target validation |
| Data | Migrations in sync with the model |

---

## ☁️ Deployment

### Backend — Azure Container Apps

| Workflow | Trigger | Steps |
|----------|---------|-------|
| `pr-checks.yml` | Pull request → `main` | Backend: restore (fails on high/critical vulnerable packages) · build · test. Frontend: `npm ci` · build |
| `deploy-api.yml` | Push to `main` (API paths) | Restore · test · Docker build · image scan · push to ACR · deploy new revision (OIDC login) |

**Database:** Azure Database for PostgreSQL – Flexible Server.

<details>
<summary><b>Container App configuration</b></summary>
<br/>

Secrets are stored as Container App secrets and referenced by environment variables:

| Name | Value |
|------|-------|
| `ConnectionStrings__Db` | Flexible Server connection string (`SSL Mode=Require`) |
| `Telegram__BotToken` | Bot token *(secret)* |
| `Telegram__WebhookSecret` | Webhook secret token *(secret)* |
| `Telegram__WebhookUrl` | `https://<api-host>/api/telegram/webhook` |
| `Llm__ApiKey` | Groq API key *(secret)* |
| `Watchdog__CollectorEnabled` | `true` to run the Watchdog collectors |
| `Watchdog__AdminKey` | Admin key for Watchdog endpoints *(secret)* |

**Notes**
- Ingress terminates TLS; the container serves HTTP on port 8080.
- SignalR runs over WebSockets through Container Apps ingress.
- Keep the app at **one replica** (min = max = 1): migrations run on startup and the monitors are single background loops.
- Health probes: liveness `/health/live`, readiness `/health/ready`.

</details>

### Frontend — Vercel

```bash
cd CEX-DEX-Parser/cex-dex-client
vercel deploy
```

The custom domain **cryptoscan.tech** points to the Vercel deployment. Security headers and CSP are defined in `vercel.json`, and the API's CORS policy must allow the domain.

---

## ⚙️ Configuration Reference

| Setting | Default | Location |
|---------|---------|----------|
| Price refresh (dashboard cache) | 30 s | `PriceMonitorService._priceInterval` |
| History save + alert check | 5 min | `PriceMonitorService._alertInterval` |
| Arbitrage threshold | 3% | `ArbitrageDetector` |
| PancakeSwap trade size | $500 | `PancakeSwapClient.TradeSizeUsd` |
| PancakeSwap max price impact | 100 bps | `PancakeSwapClient.MaxImpactBps` |
| PancakeSwap min round trip | 97% | `PancakeSwapClient.MinRoundTrip` |
| Telegram cooldown | 4 min | `TelegramNotifier._cooldown` |
| Price history retention | 90 days | `Retention:PriceHistoryDays` |
| LLM provider / model | Groq / `openai/gpt-oss-120b` | `Llm` section |
| AI summary cache | 30 min | `Llm:CacheMinutes` |
| Rate limits (per IP) | API 60 · LLM 3 · webhook 120 | `Program.cs` |
| Watchdog breach open / close | 10 fail / 3 ok minutes | `BreachRules` |
| Watchdog default KPI target | 150 bps spread @ $1,000 · $5,000 depth/side within ±2% · 90% uptime | `watchdog-watchlist.json` |

---

## 📂 Project Structure

<details>
<summary><b>Show tree</b></summary>

```
CryptoScan/
├── CEX-DEX-Parser/                    # CryptoScan API (.NET 10)
│   ├── Controllers/                   # Prices, Alerts, Insights, Watchlist, Telegram webhook, Health
│   ├── Data/                          # AppDbContext, entities, design-time factory
│   ├── Migrations/                    # EF Core migrations
│   ├── DTOs/ · Mappers/ · Models/ · Metadata/
│   ├── Hubs/AlertHub.cs               # SignalR hub
│   ├── Security/                      # API hardening, Telegram secret filter
│   ├── Services/
│   │   ├── ExchangeClients/           # Binance, Bybit, Coinbase, KuCoin, OKX, PancakeSwap, Hyperliquid
│   │   ├── Insights/                  # Alert digest + AI summary service and prompts
│   │   ├── LLM/                       # OpenAI-compatible LLM client (Groq)
│   │   ├── Storage/                   # Store interfaces + Postgres implementations
│   │   ├── Watchlist/                 # Watched pairs + KPI target validation
│   │   ├── PriceMonitorService.cs     # 30 s refresh, 5 min history + alerts
│   │   ├── ArbitrageDetector.cs · AlertService.cs · PriceCache.cs
│   │   ├── RetentionService.cs        # Daily cleanup of old snapshots
│   │   └── Telegram*.cs · TrackedPairs.cs
│   ├── Watchdog/
│   │   ├── Feeds/                     # Gate + MEXC WebSocket depth feeds
│   │   ├── Books/ · Collectors/       # Order books, sync, collector service
│   │   ├── Metrics/                   # Per-second sampling → per-minute rows
│   │   ├── Kpi/                       # KPI calculator, breach rules
│   │   ├── Alerts/                    # Breach alerts → private Telegram chat
│   │   └── Reports/                   # Weekly HTML reports + AI summary
│   ├── watchdog-watchlist.json        # Watchlist seed + default KPI target
│   ├── Dockerfile
│   ├── Program.cs
│   └── cex-dex-client/                # React + Vite dashboard
│       ├── src/components/            # Welcome, Dashboard, PairCard, AlertsSidebar, AiSummaryPanel…
│       ├── src/config/contacts.js     # Contact links on the welcome page
│       ├── src/services/              # REST + SignalR helpers
│       └── vercel.json                # Security headers + CSP
├── CEX-DEX-Parser.Tests/              # xUnit tests
├── docker-compose.yml                 # Postgres 18 + API for local development
├── dotnet-tools.json                  # Pinned dotnet-ef
└── .github/workflows/                 # PR checks + deploy to Azure
```

</details>

---

## 📝 Changelog

<details open>
<summary><b>December 2026</b></summary>

- **Liquidity Watchdog:** Gate & MEXC order-book collectors, per-minute KPI sampler, collector health, KPI engine, breach detection with private alerts, and weekly reports with an AI summary
- **Security hardening:** API security headers + HSTS, RFC 7807 errors, frontend CSP, Telegram webhook secret, per-IP rate limits
- **CI:** PR checks workflow (backend build + test, vulnerable-package gate, frontend build); deploy pipeline runs tests and scans the image
- **Pairs:** added HYPE, NEAR, ZEC, ENA; removed delisted APEX; fixed Coinbase rate limiting
- **Dashboard:** welcome page with contacts; AI Summary can be cleared and collapsed
- Upgraded to **.NET 10 (LTS)** and EF Core 10; pinned `dotnet-ef`
- Added `RetentionService`, health checks, `docker-compose.yml`, and xUnit tests
- `/api/prices` served from an in-memory `PriceCache` (2–9 s → ~20–50 ms)
- SignalR switched to WebSockets only; CORS preflights cached for 1 hour
- Proprietary license added

</details>

<details>
<summary><b>November 2026</b></summary>

- Fixed a PancakeSwap price bug where DexScreener sometimes returned the *other* token's price, producing false alerts
- PancakeSwap prices now come from the quote API with round-trip and price-impact verification
- Fixed 24h volume for Coinbase, KuCoin, Bybit and Hyperliquid; Hyperliquid now covers PEPE and SHIB (`kPEPE` / `kSHIB`)
- Fixed micro-priced tokens displaying as `$0.0000`
- Migrated storage from JSON files to PostgreSQL with EF Core migrations
- Added AI alert summaries via Groq
- Containerized the API and moved hosting to Azure Container Apps via ACR, with GitHub Actions CI/CD
- Launched **cryptoscan.tech**

</details>

<details>
<summary><b>Earlier</b></summary>

- Multi-subscriber Telegram broadcasting via webhook controller
- Fixed a `SemaphoreSlim` deadlock in the old JSON storage layer
- Resolved SignalR/CORS issues between Vercel and Azure
- Traced production 500 errors to a missing Telegram bot token

</details>

---

## 🗺️ Roadmap

- [x] PostgreSQL + EF Core migrations
- [x] AI alert summaries via Groq
- [x] Docker + Azure Container Apps + GitHub Actions CI/CD
- [x] Custom domains (`cryptoscan.tech`, `api.cryptoscan.tech`)
- [x] Cached price endpoint, WebSocket-only SignalR
- [x] Health checks, retention job, xUnit tests in CI
- [x] `docker-compose.yml` for one-command local setup
- [x] Security hardening (headers, CSP, rate limits, webhook secret)
- [x] Order-book depth metrics, KPI engine, breach alerts, weekly reports
- [x] Welcome page for prospective customers
- [ ] Pull images from ACR with a managed identity
- [ ] EF Core migration bundles in CI/CD instead of migrating on startup
- [ ] Slack and signed webhook alert channels
- [ ] B2B SaaS offering: accounts, API keys, per-customer alert settings and KPI dashboards

---

## 📬 Contact

Interested in the data, a custom integration, or working together?

<div align="center">

[![LinkedIn](https://img.shields.io/badge/LinkedIn-Oleksandr_Novytskyi-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white)](https://www.linkedin.com/in/oleksandr-novytskyi-928489201/)
[![Telegram](https://img.shields.io/badge/Telegram-@nikromancer10-26A5E4?style=for-the-badge&logo=telegram&logoColor=white)](https://t.me/nikromancer10)

</div>

---

## 📄 License

**Proprietary.** © 2026 Oleksandr Novytskyi. All rights reserved.
You may view this repository to evaluate the work (for example, as part of a hiring or technical review). Copying, modifying, distributing or using it in any product or service requires prior written permission. See [`LICENSE`](LICENSE) for the full terms.

<div align="center">
<br/>
<sub>Built with .NET, React and a lot of order books ⚡</sub>
</div>
