import { BASE_PRICE, HISTORY } from './marketSim';

const W = 300;
const H = 120;
const STEP = W / (HISTORY - 2);
const LOW = BASE_PRICE * 0.985;
const HIGH = BASE_PRICE * 1.009;

const x = i => (i * STEP).toFixed(1);
const y = price => (H - ((price - LOW) / (HIGH - LOW)) * H).toFixed(1);
const line = (points, key) => points.map((p, i) => `${x(i)},${y(p[key])}`).join(' L');

/** Mid price with the best bid/ask envelope, which visibly widens during a breach. */
export default function PriceChart({ history, tick, breached }) {
  const envelope = `M${line(history, 'ask')} L${history
    .map((p, i) => `${x(i)},${y(p.bid)}`)
    .reverse()
    .join(' L')} Z`;

  return (
    <svg className={`chart ${breached ? 'is-breached' : ''}`} viewBox={`0 0 ${W} ${H}`} preserveAspectRatio="none">
      {[0.25, 0.5, 0.75].map(f => (
        <line key={f} className="chart-grid" x1="0" x2={W} y1={H * f} y2={H * f} />
      ))}
      {/* Remounting per tick restarts the one-step slide, so the line scrolls smoothly. */}
      <g key={tick} className="chart-slide" style={{ '--chart-step': `${STEP}px` }}>
        <path className="chart-envelope" d={envelope} />
        <path className="chart-line" d={`M${line(history, 'mid')}`} />
      </g>
    </svg>
  );
}
