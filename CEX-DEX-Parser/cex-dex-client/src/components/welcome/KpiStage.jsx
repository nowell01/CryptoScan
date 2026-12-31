import { useTransform } from 'motion/react';
import * as m from 'motion/react-m';
import { TARGETS, createIllustrationBook, walkBook } from './marketSim';
import OrderBook from './OrderBook';

const { bids, asks, kpi } = createIllustrationBook();
const SIDES = { bid: bids, ask: asks };

const usd = n => `$${Math.round(n).toLocaleString('en-US')}`;
const inBand = level => Math.abs(level.price / kpi.mid - 1) <= TARGETS.bandPct / 100;

// Where along the order (0..1) each level starts and finishes being consumed.
const FILLS = Object.fromEntries(Object.entries(SIDES).map(([side, levels]) => {
  let used = 0;
  return [side, walkBook(levels, TARGETS.orderUsd).taken.map((usdTaken, i) => {
    const from = used / TARGETS.orderUsd;
    used += usdTaken;
    return usdTaken > 0 ? { from, to: used / TARGETS.orderUsd, share: usdTaken / levels[i].usd } : null;
  })];
}));

// Share of each hour within target, in percent (illustrative).
const HOURS = [99, 98, 97, 42, 35, 88, 97, 99, 100, 99, 98, 100, 99, 97, 71, 96, 99, 100, 98, 99, 100, 99, 98, 99];
const WORST = 75;
const UPTIME = HOURS.reduce((a, b) => a + b, 0) / HOURS.length;

function Fill({ p, from, to, share }) {
  const scaleX = useTransform(p, [from, to], [0, share]);
  return <m.span className="ob-fill" style={{ scaleX }} />;
}

function Hour({ p, index, pct }) {
  const start = (index / HOURS.length) * 0.85;
  const scaleY = useTransform(p, [start, start + 0.12], [0, pct / 100]);
  return (
    <span className={`hour ${pct < WORST ? 'is-worst' : ''}`}>
      <m.span className="hour-fill" style={{ scaleY }} />
    </span>
  );
}

function Count({ p, to, format }) {
  const text = useTransform(p, v => format(to * v));
  return <m.strong className="stage-value">{text}</m.strong>;
}

const READOUTS = {
  spread: p => (
    <div className="stage-stat">
      <span>Spread at {usd(TARGETS.orderUsd)} order size</span>
      <Count p={p} to={kpi.spreadBps} format={v => `${Math.round(v)} bps`} />
      <span className="stage-target">Target ≤ {TARGETS.spreadBps} bps</span>
    </div>
  ),
  depth: p => (
    <>
      <div className="stage-stat">
        <span>Bids within ±{TARGETS.bandPct}%</span>
        <Count p={p} to={kpi.bidDepth} format={usd} />
        <span className="stage-target">Target ≥ {usd(TARGETS.depthUsd)}</span>
      </div>
      <div className="stage-stat">
        <span>Asks within ±{TARGETS.bandPct}%</span>
        <Count p={p} to={kpi.askDepth} format={usd} />
        <span className="stage-target">Target ≥ {usd(TARGETS.depthUsd)}</span>
      </div>
    </>
  ),
  uptime: p => (
    <div className="stage-stat">
      <span>Time within target today</span>
      <Count p={p} to={UPTIME} format={v => `${v.toFixed(1)}%`} />
      <span className="stage-target">Target ≥ {TARGETS.uptimePct}%</span>
    </div>
  ),
};

/** Illustration for one KPI. `p` is a 0..1 motion value that plays it. */
export default function KpiStage({ mode, p }) {
  const overlay = mode === 'spread'
    ? (side, i) => FILLS[side][i] && <Fill key={mode} p={p} {...FILLS[side][i]} />
    : undefined;
  const rowClass = (side, i) => {
    if (mode === 'spread') return FILLS[side][i] ? '' : 'is-dim';
    if (mode === 'depth') return inBand(SIDES[side][i]) ? 'is-band' : 'is-dim';
    return '';
  };

  return (
    <div className={`stage stage--${mode}`} aria-hidden="true">
      <div className="stage-bar"><span>TOKEN/USDT</span><span>Simulated data</span></div>
      <div className="stage-view">
        <div className="stage-book">
          <OrderBook bids={bids} asks={asks} mid={kpi.mid} rows={bids.length} overlay={overlay} rowClass={rowClass} />
        </div>
        {mode === 'uptime' && (
          <div className="stage-hours">
            <div className="hours">
              {HOURS.map((pct, i) => <Hour key={i} p={p} index={i} pct={pct} />)}
            </div>
            <div className="hours-axis"><span>00:00</span><span>12:00</span><span>24:00</span></div>
            <div className="hours-key"><span>In target</span><span className="is-worst">Worst hours</span></div>
          </div>
        )}
      </div>
      <div className="stage-readout" key={mode}>{READOUTS[mode](p)}</div>
    </div>
  );
}
