# CryptoScan

**CryptoScan** is a full-stack, real-time crypto arbitrage monitoring platform. It tracks price spreads across **5 centralized** and **2 decentralized exchanges**, detects arbitrage opportunities, stores price and alert history in **PostgreSQL**, generates **AI-written alert summaries**, and delivers live alerts through a React dashboard and a Telegram bot.

**Live app:** https://cryptoscan.tech  
**Backend API:** https://api.cryptoscan.tech

---

## Overview

CryptoScan refreshes prices for 21 trading pairs across 7 exchanges every **30 seconds** and serves them to the dashboard from an in-memory cache. Every **5 minutes** it saves a snapshot to PostgreSQL and checks for arbitrage; an alert fires whenever a spread reaches 3%. Alerts are pushed to the React frontend in real time over a SignalR WebSocket and sent to all Telegram subscribers. An LLM (via Groq) turns recent alert data into short, plain-language insights.

```
Exchanges ─► PriceMonitorService (every 30 s)
                    │
                    ├─► PriceCache (in memory) ─► GET /api/prices (~20–50 ms)
                    │
                    └─ every 5 min ─┬─► IPriceHistoryStore ─► PostgreSQL (price_snapshots, exchange_prices)
                                    ▼
                          ArbitrageDetector (spread ≥ 3%)
                                    │
                                    ▼
                               AlertService
                    ┌───────────────┼───────────────┐
                    ▼               ▼               ▼
               SignalR Hub   TelegramNotifier  IAlertLogStore ─► PostgreSQL (alert_logs)
               (dashboard)   (all subscribers)        │
                                                      ▼
                                       AlertInsightsService ─► Groq LLM ─► AI summary

RetentionService (daily) ─► deletes price snapshots older than 90 days
```

### Deployment architecture

```
GitHub (push to main)
        │
        ▼
GitHub Actions ─► docker build ─► Azure Container Registry
                                          │
                                          ▼
                          Azure Container Apps (CryptoScan API, Linux)
                          health probes: /health/live, /health/ready
                                          │
                                          ▼
                     Azure Database for PostgreSQL – Flexible Server

Vercel (CryptoScan frontend, cryptoscan.tech) ─► REST + SignalR (WebSockets) ─► CryptoScan API
```

---

## Tech Stack

### Backend — `CEX-DEX-Parser/` (CryptoScan API)
| Layer | Technology |
|-------|-----------|
| Runtime | .NET 10 (LTS) / ASP.NET Core |
| Database | PostgreSQL 18 (local) / Azure Database for PostgreSQL Flexible Server (production) |
| ORM / Migrations | Entity Framework Core 10 + Npgsql, snake_case naming (`EFCore.NamingConventions`) |
| Real-time | SignalR (`AlertHub`), WebSockets only |
| Background work | `BackgroundService` (`PriceMonitorService`, `RetentionService`) |
| Caching | `PriceCache` (prices), `IMemoryCache` (AI summaries) |
| AI | Groq API (LLM alert summaries) via `AlertInsightsService` |
| Notifications | Telegram Bot API (`Telegram.Bot`) |
| Health checks | ASP.NET Core health checks (liveness + Postgres readiness) |
| Testing | xUnit (`CEX-DEX-Parser.Tests/`) |
| Containerization | Docker (Linux image) |
| Hosting | Azure Container Apps, images in Azure Container Registry |
| CI/CD | GitHub Actions (build and deploy on push to `main`) |

### Frontend — `cex-dex-client/` (CryptoScan dashboard)
| Layer | Technology |
|-------|-----------|
| Framework | React + Vite |
| Real-time | `@microsoft/signalr` (WebSockets, negotiation skipped) |
| Styling | CSS / Tailwind |
| Hosting | Vercel, custom domain `cryptoscan.tech` |

---

## Exchanges

| Exchange | Type | Price source | 24h volume |
|----------|------|--------------|------------|
| Binance | CEX | REST API | quote volume (USDT) |
| Coinbase | CEX | Exchange API `/products/{id}/ticker` (USDT market, USD fallback) | base volume × price |
| KuCoin | CEX | `/api/v1/market/stats` | `volValue` (USDT) |
| Bybit | CEX | `/v5/market/tickers` | `turnover24h` (USDT) |
| OKX | CEX | REST API | quote volume (USDT) |
| PancakeSwap | DEX (BSC) | PancakeSwap Unified Swap API (`/v1/quote`) | DexScreener (sum of PancakeSwap pairs) |
| Hyperliquid | DEX (perps) | Info API `metaAndAssetCtxs` | `dayNtlVlm` (USD notional) |

---

## Monitored Trading Pairs

CryptoScan tracks 21 pairs, defined once in `TrackedPairs`:

`BTC/USDT` `ETH/USDT` `SOL/USDT` `XRP/USDT` `SUI/USDT` `DOGE/USDT` `ADA/USDT` `LTC/USDT` `AVAX/USDT` `GRAM/USDT` `AAVE/USDT` `APEX/USDT` `ARB/USDT` `BNB/USDT` `STRK/USDT` `TRX/USDT` `PEPE/USDT` `LINK/USDT` `TRUMP/USDT` `SHIB/USDT` `XLM/USDT`

Not every pair is listed on every exchange; a pair is compared across whichever exchanges return a valid price.

---

## Key Features

### Real-Time Price Monitoring
- `PriceMonitorService` refreshes all 7 exchanges every **30 seconds** and stores the result in `PriceCache`
- `GET /api/prices` is served from memory (no exchange calls per request): about **20–50 ms** instead of 2–9 s
- Exchange APIs are called in parallel (`IHttpClientFactory`, `Task.WhenAll`) and normalized into one data model
- **Fault isolation:** each exchange call is wrapped in `SafeGet`, so one failing exchange never drops a symbol or the whole cycle
- `PriceComparisonCalculator` ignores missing and non-positive prices before computing spreads
- Snapshots are persisted to PostgreSQL every **5 minutes** (one `price_snapshots` row per symbol, one `exchange_prices` row per exchange)

### Arbitrage Detection
- `ArbitrageDetector` fires an alert when a symbol's spread reaches **3%**
- Spread % is measured against the lowest valid price; at least two exchanges are required
- Each alert records low/high exchange, low/high price, and spread %

### PancakeSwap Price Verification
DEX prices are checked before they can trigger an alert:
- Prices come from the **PancakeSwap quote API** at a realistic **$500** trade size, using pinned BEP-20 contract addresses
- **Round-trip check:** buy $500 of the token, quote selling it back; less than 97% returned → price rejected
- **Price impact check:** more than 1% market impact (excluding pool fees) on either leg → price rejected
- Reported price is the midpoint of the buy and sell prices; token decimals are read from the quote response
- Rejected prices are logged as `UNTRUSTED` with the reason; tokens without a route (HTTP 404) are skipped
- Tokens with no official BSC liquidity (SUI, APEX, STRK, TRUMP, XLM) are not mapped

### AI Alert Summaries (Groq)
- `AlertInsightsService` sends **aggregated** recent alert data (not raw rows) to a Groq-hosted LLM
- Returns a short, plain-language summary: which pairs and exchanges are producing spreads, how often, and notable patterns
- Results are cached with `IMemoryCache` and rate-limited (2 requests/minute) to stay within Groq free-tier limits
- Model: `openai/gpt-oss-120b`
- Summaries are informational only, not trading advice

### Live Dashboard (React)
- Connects to `/hubs/alerts` over a **WebSocket** (SignalR negotiation skipped) for instant alert delivery
- Live price comparisons per symbol with highest/lowest exchange highlighted
- Adaptive price formatting, so micro-priced tokens (SHIB, PEPE) display correctly
- Real-time alerts panel, alert history panel, and AI insights
- Auto-refreshes price data every 30 seconds
- Fully responsive — mobile and desktop
- Served at **cryptoscan.tech**

### Telegram Bot Notifications
- Users subscribe by sending `/start` to the CryptoScan bot
- `TelegramWebhookRegistrar` registers the webhook automatically on startup (with a secret token) when `Telegram:WebhookUrl` is configured; local runs without it never overwrite the live webhook
- Chat IDs stored in PostgreSQL (`telegram_subscribers`) via `/api/telegram/webhook`
- Duplicate `/start` messages are ignored atomically (`INSERT … ON CONFLICT DO NOTHING`)
- Every alert is broadcast to **all subscribers**, with a per-symbol **4-minute cooldown**

### Alert History
- All fired alerts stored in PostgreSQL (`alert_logs`), indexed by time and by symbol + time
- Accessible via `GET /api/alerts/history`

### Data Retention
- `RetentionService` runs daily and deletes price snapshots older than **90 days** (configurable)
- Uses a single `ExecuteDeleteAsync` statement; child `exchange_prices` rows are removed by `ON DELETE CASCADE`
- Indexed on `captured_at`, so the delete takes milliseconds

### Health Checks
- `GET /health/live` — process is responding (Container Apps liveness probe)
- `GET /health/ready` — PostgreSQL is reachable (readiness probe)

---

## Data Layer

CryptoScan storage moved from JSON flat files to **PostgreSQL with EF Core migrations** (in production since November 2026).

| Table | Contents |
|-------|----------|
| `price_snapshots` | One row per symbol per saved scan: spread, spread %, highest/lowest exchange, captured time |
| `exchange_prices` | Per-exchange price and 24h volume for each snapshot (FK → `price_snapshots`, cascade delete) |
| `alert_logs` | Fired arbitrage alerts |
| `telegram_subscribers` | Telegram chat IDs |
| `__EFMigrationsHistory` | Applied migrations (managed by EF Core) |

**Design notes**
- **Storage abstraction:** services depend on `IPriceHistoryStore`, `IAlertLogStore`, and `IChatIdStore` (`Services/Storage/`), not on the database directly.
- **Singleton-safe data access:** stores use `IDbContextFactory<AppDbContext>`, creating a short-lived context per operation, so they work inside singletons and background services.
- **Exact prices:** decimals map to unbounded `numeric`, so micro-priced tokens (PEPE, SHIB) and BTC are stored without rounding.
- **UTC everywhere:** all timestamps are normalised to UTC (`timestamp with time zone`).
- **Migrations applied on startup** with `Database.MigrateAsync()` (single-replica deployment).
- **Retention:** price history is kept for 90 days; alerts are kept indefinitely.

---

## Project Structure

```
CryptoScan/
├── CEX-DEX-Parser/                       # CryptoScan API (.NET 10)
│   ├── Controllers/
│   │   ├── AlertsController.cs           # GET /api/alerts/history, AI insights
│   │   ├── PricesController.cs           # GET /api/prices, /api/prices/{symbol} (served from PriceCache)
│   │   └── TelegramWebhookController.cs  # POST /api/telegram/webhook
│   ├── Data/
│   │   ├── AppDbContext.cs               # EF Core context + table configuration
│   │   ├── DesignTimeDbContextFactory.cs # Used by `dotnet ef`
│   │   └── Entities/                     # PriceSnapshot, ExchangePriceRow, TelegramSubscriber
│   ├── Migrations/                       # EF Core migrations
│   ├── DTOs/
│   ├── Hubs/
│   │   └── AlertHub.cs                   # SignalR hub
│   ├── Mappers/
│   │   └── PriceComparisonMapper.cs      # Model → DTO
│   ├── Metadata/
│   ├── Models/
│   │   ├── AlertLog.cs
│   │   ├── ExchangePrice.cs
│   │   └── PriceComparison.cs
│   ├── Services/
│   │   ├── Storage/                      # IChatIdStore, IAlertLogStore, IPriceHistoryStore + Postgres implementations
│   │   ├── AlertInsightsService.cs       # Groq LLM alert summaries
│   │   ├── AlertService.cs               # Log + broadcast + Telegram
│   │   ├── ArbitrageDetector.cs          # Alert threshold logic
│   │   ├── ExchangeService.cs            # Calls all exchange clients (SafeGet)
│   │   ├── PriceComparisonCalculator.cs  # Spread / spread % calculation
│   │   ├── PriceCache.cs                 # In-memory latest prices
│   │   ├── PriceMonitorService.cs        # BackgroundService: 30 s refresh, 5 min history + alerts
│   │   ├── RetentionService.cs           # BackgroundService: daily cleanup of old snapshots
│   │   ├── PostgresHealthCheck.cs        # Readiness check
│   │   ├── TelegramNotifier.cs           # Broadcast to all subscribers
│   │   ├── TelegramWebhookRegistrar.cs   # Registers the Telegram webhook on startup
│   │   ├── TrackedPairs.cs               # The 21 monitored pairs
│   │   └── *Client.cs                    # Binance, Bybit, Coinbase, KuCoin, OKX, PancakeSwap, Hyperliquid
│   ├── Dockerfile                        # Linux container image for the API
│   ├── Program.cs
│   └── cex-dex-client/                   # CryptoScan dashboard (React + Vite)
│       ├── src/
│       │   ├── services/api.js           # REST fetch helpers + API base URL
│       │   ├── services/signalr.js       # SignalR connection factory
│       │   └── components/
│       └── vite.config.js
├── CEX-DEX-Parser.Tests/                 # xUnit tests
├── .config/dotnet-tools.json             # Pinned dotnet-ef version
└── .github/workflows/                    # GitHub Actions: build image → ACR → Container Apps
```

---

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| `GET` | `/api/prices` | Current prices across all exchanges (cached, refreshed every 30 s; `X-Prices-Updated` header) |
| `GET` | `/api/prices/{symbol}` | Prices for a specific symbol |
| `GET` | `/api/alerts/history` | Historical arbitrage alerts |
| `GET` | `/api/alerts/insights` | AI-generated summary of recent alerts <!-- TODO: confirm route --> |
| `POST` | `/api/telegram/webhook` | Telegram bot webhook (receives `/start`) |
| `GET` | `/health/live` | Liveness check |
| `GET` | `/health/ready` | Readiness check (PostgreSQL) |
| `WS` | `/hubs/alerts` | SignalR hub — real-time alert stream |

---

## Setup & Configuration

### Prerequisites
- .NET 10 SDK
- PostgreSQL 18 (Homebrew, Postgres.app, or Docker)
- Node.js 18+
- Docker (to build and run the container image locally)
- A Telegram bot token ([@BotFather](https://t.me/BotFather))
- A Groq API key ([console.groq.com](https://console.groq.com))

The EF Core CLI is pinned in the repo, so no global install is needed:

```bash
dotnet tool restore
```

CryptoScan is developed on both macOS (Rider) and Windows (Visual Studio); the steps below work on either.

### QuickStart
```bash
docker compose up --build
npm run dev # from CEX-DEX-Parser/cex-dex-client
```

**To shutdown**
```bash
docker compose down -v
```

### 1. Database

```sql
CREATE ROLE cryptoscan_app WITH LOGIN PASSWORD '<local-password>';
CREATE DATABASE cryptoscan OWNER cryptoscan_app;
```

### 2. Secrets (never commit these)

```bash
cd CEX-DEX-Parser
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Db" "Host=localhost;Port=5432;Database=cryptoscan;Username=cryptoscan_app;Password=<local-password>"
dotnet user-secrets set "Telegram:BotToken" "<bot-token>"
dotnet user-secrets set "Groq:ApiKey" "<groq-api-key>"
```

Do **not** set `Telegram:WebhookUrl` locally — without it, local runs never overwrite the production webhook.

Non-secret settings stay in `appsettings.json`:

```json
{
  "ExchangeApis": {
    "Binance": "https://api.binance.com",
    "Coinbase": "https://api.exchange.coinbase.com",
    "KuCoin": "https://api.kucoin.com",
    "Bybit": "https://api.bybit.com",
    "OKX": "https://www.okx.com",
    "PancakeSwap": "https://api.dexscreener.com",
    "Hyperliquid": "https://api.hyperliquid.xyz"
  },
  "Retention": {
    "PriceHistoryDays": 90
  }
}
```

(`ExchangeApis:PancakeSwap` is the DexScreener client used for PancakeSwap volume; prices come from `https://swap.pancakeswap.com`.)

### 3. Migrations

```bash
dotnet ef database update --project CEX-DEX-Parser   # creates all tables
```

Migrations also run automatically on app startup.

### 4. Run

```bash
dotnet run --project CEX-DEX-Parser                  # CryptoScan API
cd CEX-DEX-Parser/cex-dex-client && npm install && npm run dev   # CryptoScan dashboard
```

The frontend runs on `http://localhost:3000` and connects to the API base URL defined in `src/services/api.js`.

### 5. Tests

```bash
dotnet test
```

The test suite covers:
- `PancakeSwapClient` — round-trip and price-impact rejection, missing routes, volume failures (fake HTTP, no network)
- `PriceComparisonCalculator` — spread %, null/zero prices, micro-priced tokens, rounding
- `ArbitrageDetector` — 3% boundary, single-exchange and empty-price cases
- `PriceComparisonMapper` — DTO mapping

### 6. (Optional) Run the API in Docker

```bash
cd CEX-DEX-Parser
docker build -t cryptoscan-api .
docker run --rm -p 8080:8080 \
  -e ConnectionStrings__Db="Host=host.docker.internal;Port=5432;Database=cryptoscan;Username=cryptoscan_app;Password=<local-password>" \
  -e Telegram__BotToken="<bot-token>" \
  -e Groq__ApiKey="<groq-api-key>" \
  cryptoscan-api
```

### Working with migrations

```bash
dotnet ef migrations add <Name> --project CEX-DEX-Parser   # after changing entities / AppDbContext
dotnet ef migrations has-pending-model-changes --project CEX-DEX-Parser
dotnet ef migrations script --project CEX-DEX-Parser       # review SQL before applying
```

Every model change needs a migration: the app refuses to start (`PendingModelChangesWarning`) if the model and migrations are out of sync. Applied migrations are never edited — fixes go in a new migration.

---

## Deployment

### Backend — Azure Container Apps

The CryptoScan API ships as a Linux Docker image and runs on **Azure Container Apps** (currently an express environment; moving to a standard environment is next on the roadmap).

**Pipeline (GitHub Actions, on push to `main`):**
1. Build the Docker image from `CEX-DEX-Parser/Dockerfile`
2. Push it to **Azure Container Registry**
3. Deploy the new image revision to the Container App

**Database:** Azure Database for PostgreSQL – Flexible Server (Burstable B1ms, Canada Central).

**Container App configuration** (secrets stored as Container App secrets, referenced by environment variables):

| Name | Value |
|------|-------|
| `ConnectionStrings__Db` | Flexible Server connection string (`SSL Mode=Require`) |
| `Telegram__BotToken` | bot token (secret) |
| `Telegram__WebhookSecret` | webhook secret token (secret) |
| `Telegram__WebhookUrl` | `https://<api-host>/api/telegram/webhook` |
| `Groq__ApiKey` | Groq API key (secret) |

**Health probes:** HTTP liveness on `/health/live` and readiness on `/health/ready`, port 8080.

**Notes**
- Ingress is external over HTTPS and terminates TLS; the container serves plain HTTP on 8080 (HTTPS redirection is enabled only in development).
- SignalR runs over WebSockets through Container Apps ingress (HTTP/2 WebSockets in modern browsers).
- Keep the app at **one replica** (min = max = 1): migrations run on startup and the price monitor is a single background loop.
- The Flexible Server firewall must allow the Container App's outbound traffic (or use "Allow Azure services").
- GitHub Actions authenticates to Azure with a service principal / OIDC credentials stored in repository secrets.

### Frontend — Vercel

```bash
cd CEX-DEX-Parser/cex-dex-client
vercel deploy
```

The API base URL is defined once in `src/services/api.js` and reused by `signalr.js`. The custom domain **cryptoscan.tech** points to the Vercel deployment, and the API's CORS policy must allow it.

---

## Configuration Reference

| Setting | Default | Location |
|---------|---------|----------|
| Price refresh (dashboard cache) | 30 seconds | `PriceMonitorService._priceInterval` |
| History save + alert check | 5 minutes | `PriceMonitorService._alertInterval` |
| Arbitrage threshold | 3% | `ArbitrageDetector` |
| PancakeSwap trade size | $500 | `PancakeSwapClient.TradeSizeUsd` |
| PancakeSwap max price impact | 100 bps | `PancakeSwapClient.MaxImpactBps` |
| PancakeSwap min round trip | 97% | `PancakeSwapClient.MinRoundTrip` |
| Price history retention | 90 days | `Retention:PriceHistoryDays` |
| Telegram cooldown | 4 minutes | `TelegramNotifier._cooldown` |
| CORS preflight cache | 1 hour | `Program.cs` |
| Database | `ConnectionStrings:Db` | user-secrets / env var |
| AI provider | Groq | `AlertInsightsService` |
| AI summary cache | 3 minutes | `IMemoryCache` in `AlertInsightsService` |

---

## Changelog

**December 2026**
- Upgraded to **.NET 10 (LTS)** and EF Core 10 (.NET 9 reached end of support in November 2026); pinned `dotnet-ef` via a local tool manifest
- Added `RetentionService`: daily deletion of price snapshots older than 90 days, plus an index on `captured_at`
- Added an xUnit test project covering PancakeSwap verification, spread calculation, alert detection, and DTO mapping
- Extracted `PriceComparisonCalculator`; invalid (null, zero, negative) prices are now ignored, and `SafeGet` isolates failing exchanges
- Added health checks (`/health/live`, `/health/ready`) wired to Container Apps HTTP probes
- Served `/api/prices` from an in-memory `PriceCache` refreshed every 30 s (response time from 2–9 s to ~20–50 ms)
- Switched SignalR to WebSockets only (negotiation skipped) and cached CORS preflights for 1 hour
- Removed the one-time JSON importer and the unused SQLite dependency

**Late November 2026**
- Fixed a PancakeSwap price bug: DexScreener sometimes returned the price of the *other* token in a pair, producing false alerts with spreads of millions of percent
- PancakeSwap prices now come from the PancakeSwap quote API with round-trip and price-impact verification; DexScreener is used only for volume
- Fixed 24h volume for Coinbase (Exchange API), KuCoin (`market/stats`), Bybit (`turnover24h`, in USDT) and Hyperliquid (`dayNtlVlm`); Hyperliquid now covers PEPE and SHIB (`kPEPE` / `kSHIB`)
- Fixed the frontend displaying micro-priced tokens as `$0.0000`
- Telegram webhook is registered automatically on startup with a secret token

**November 2026**
- Migrated storage from JSON flat files to PostgreSQL with EF Core migrations; production database on Azure Database for PostgreSQL Flexible Server
- Added AI alert summaries via Groq (`AlertInsightsService`)
- Containerized the API with Docker and moved hosting from Windows App Service to Azure Container Apps via Azure Container Registry
- Added a GitHub Actions workflow that builds and deploys on every push to `main`
- Launched the custom domain **cryptoscan.tech**

**Earlier**
- Multi-subscriber Telegram broadcasting via webhook controller and `ChatIdStore`
- Fixed a `SemaphoreSlim` deadlock in the old JSON storage layer
- Resolved SignalR/CORS configuration issues between Vercel and Azure
- Corrected the Azure writable path for file storage
- Traced production 500 errors to a missing Telegram bot token

---

## Roadmap

- [x] PostgreSQL + EF Core migrations (replacing JSON storage)
- [x] AI alert summaries via Groq
- [x] Docker image + deployment to Azure Container Apps (Linux)
- [x] CI/CD with GitHub Actions
- [x] Custom domain for the frontend (cryptoscan.tech)
- [x] Cached price endpoint (30 s background refresh)
- [x] SignalR over WebSockets without negotiation
- [x] Health checks + Container Apps probes
- [x] Unit tests (xUnit)
- [x] Data retention job for old price snapshots
- [x] .NET 10 upgrade
- [ ] Move to a standard Container Apps environment + API domain `api.cryptoscan.tech` (managed certificate)
- [ ] `docker-compose.yml` (API + `postgres:18`) for one-command local setup
- [ ] Pull images from ACR with a managed identity (no registry password)
- [ ] Run `dotnet test` in the GitHub Actions pipeline before deploying
- [ ] `MetricsCalculator` + tests
- [ ] EF Core migration bundles in the CI/CD pipeline (instead of migrating on startup)
- [ ] Order book depth metrics (spread, depth at ±0.5 / 1 / 2%)
- [ ] Slack and signed webhook alert channels
- [ ] B2B SaaS offering (accounts, API keys, per-customer alert settings)

---

## License

MIT