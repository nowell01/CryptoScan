// Pure, seeded order-book simulation for the welcome page illustrations.
// Nothing here is real market data.

export const TARGETS = { spreadBps: 150, orderUsd: 1000, bandPct: 2, depthUsd: 5000, uptimePct: 90 };
export const LEVELS = 9;
export const HISTORY = 48;
export const BASE_PRICE = 0.42;

const TAPE_ROWS = 7;

// One loop, in ticks (2 ticks per second, 16 s in total).
const DRAIN_AT = 12;
const BREACH_AT = 17;
const ALERT_AT = 19;
const RECOVER_AT = 26;
const LOOP = 32;

// mulberry32: returns [value in 0..1, next seed]
function random(seed) {
  const next = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(next ^ (next >>> 15), 1 | next);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return [((t ^ (t >>> 14)) >>> 0) / 4294967296, next];
}

function stressAt(t) {
  if (t < DRAIN_AT) return 0;
  if (t < BREACH_AT) return (t - DRAIN_AT + 1) / (BREACH_AT - DRAIN_AT);
  if (t < RECOVER_AT) return 1;
  return Math.max(0, 1 - (t - RECOVER_AT + 1) / 4);
}

function phaseAt(t) {
  if (t < DRAIN_AT) return 'healthy';
  if (t < BREACH_AT) return 'draining';
  if (t < RECOVER_AT) return 'breach';
  return 'recovering';
}

function buildSide(side, ref, stress, jitter) {
  const isBid = side === 'bid';
  const start = 0.15 + stress * (isBid ? 0.8 : 0.15);
  const keep = isBid ? 1 - 0.6 * stress : 1;
  let total = 0;
  return jitter.map((j, i) => {
    const offset = (start + i * 0.22) / 100;
    const price = ref * (isBid ? 1 - offset : 1 + offset);
    const usd = (420 + 150 * i) * keep * (0.85 + 0.3 * j);
    total += usd;
    return { price, usd, total };
  });
}

/** How much of each level a market order of `orderUsd` would consume, and its average price. */
export function walkBook(levels, orderUsd) {
  let left = orderUsd;
  let qty = 0;
  const taken = levels.map(({ price, usd }) => {
    const use = Math.min(left, usd);
    left -= use;
    qty += use / price;
    return use;
  });
  if (left > 0) qty += left / levels[levels.length - 1].price;
  return { taken, avgPrice: orderUsd / qty };
}

export function measure(bids, asks) {
  const mid = (bids[0].price + asks[0].price) / 2;
  const band = TARGETS.bandPct / 100;
  const inBand = l => Math.abs(l.price / mid - 1) <= band;
  const sum = levels => levels.filter(inBand).reduce((acc, l) => acc + l.usd, 0);
  const buy = walkBook(asks, TARGETS.orderUsd).avgPrice;
  const sell = walkBook(bids, TARGETS.orderUsd).avgPrice;
  return {
    mid,
    spreadBps: ((buy - sell) / mid) * 10_000,
    bidDepth: sum(bids),
    askDepth: sum(asks),
  };
}

export function step(prev) {
  let seed = prev.seed;
  const rnd = () => {
    const [value, next] = random(seed);
    seed = next;
    return value;
  };

  const tick = prev.tick + 1;
  const t = tick % LOOP;
  const stress = stressAt(t);
  const drift = (BASE_PRICE * (1 - 0.003 * stress) - prev.ref) * 0.15;
  const ref = prev.ref + drift + (rnd() - 0.5) * BASE_PRICE * 0.0022;

  const nudge = jitter => jitter.map(j => j + (rnd() - j) * 0.35);
  const bidJitter = nudge(prev.bidJitter);
  const askJitter = nudge(prev.askJitter);
  const bids = buildSide('bid', ref, stress, bidJitter);
  const asks = buildSide('ask', ref, stress, askJitter);
  const kpi = measure(bids, asks);

  const breached = kpi.spreadBps > TARGETS.spreadBps
    || Math.min(kpi.bidDepth, kpi.askDepth) < TARGETS.depthUsd;
  // Rolling uptime: dips while out of target, then slowly recovers.
  const uptime = breached ? prev.kpi.uptime - 0.25 : prev.kpi.uptime + (96.4 - prev.kpi.uptime) * 0.12;

  const side = rnd() > 0.5 - 0.25 * stress ? 'sell' : 'buy';
  const trade = {
    id: tick,
    side,
    price: side === 'buy' ? asks[0].price : bids[0].price,
    qty: 60 + rnd() * rnd() * 2400,
  };

  return {
    seed,
    tick,
    ref,
    stress,
    phase: phaseAt(t),
    alert: t >= ALERT_AT && t < RECOVER_AT + 2,
    bidJitter,
    askJitter,
    bids,
    asks,
    kpi: { ...kpi, uptime },
    history: [...prev.history, { mid: kpi.mid, bid: bids[0].price, ask: asks[0].price }].slice(-HISTORY),
    trades: [trade, ...prev.trades].slice(0, TAPE_ROWS),
  };
}

/** A market with full history, `offset` ticks into the healthy part of the loop. */
export function createMarket({ seed = 7, offset = 0 } = {}) {
  let state = {
    seed,
    tick: -1,
    ref: BASE_PRICE,
    bidJitter: Array(LEVELS).fill(0.5),
    askJitter: Array(LEVELS).fill(0.5),
    history: [],
    trades: [],
    kpi: { uptime: 96.4 },
  };
  for (let i = 0; i < LOOP * 2 + 1 + offset; i++) state = step(state);
  return state;
}

/** A frozen frame with the alert showing, used when motion is reduced. */
export const createBreachFrame = () => createMarket({ offset: ALERT_AT + 3 });

/** A static, healthy book that extends past the ±2% band, for the KPI illustrations. */
export function createIllustrationBook(levels = 10) {
  const jitter = salt => Array.from({ length: levels }, (_, i) => random(salt + i * 101)[0]);
  const bids = buildSide('bid', BASE_PRICE, 0, jitter(3));
  const asks = buildSide('ask', BASE_PRICE, 0, jitter(11));
  return { bids, asks, kpi: measure(bids, asks) };
}
