import Watchdog from './Watchdog';
import './Illustrations.css';

// Market illustrations for the cards. All figures are examples.
const T = ({ x, y, children, className = '', anchor }) => (
  <text x={x} y={y} textAnchor={anchor} className={className}>{children}</text>
);

const Paw = ({ x, y, s = 1 }) => (
  <g transform={`translate(${x} ${y}) scale(${s})`} className="il-paw">
    <ellipse cx="0" cy="4" rx="6" ry="5" />
    <circle cx="-7" cy="-3" r="2.4" /><circle cx="-2.6" cy="-7" r="2.6" /><circle cx="2.6" cy="-7" r="2.6" /><circle cx="7" cy="-3" r="2.4" />
  </g>
);

function Targets() {
  const rows = [['Spread', '≤ 150 bps', 0.42], ['Depth', '≥ $5,000', 0.62], ['Uptime', '≥ 90%', 0.86]];
  return (
    <>
      <rect x="20" y="8" width="280" height="134" rx="8" className="il-card" />
      <T x="34" y="28" className="il-strong">Market-making agreement</T>
      <Paw x={280} y={25} />
      {rows.map(([name, value, at], i) => (
        <g key={name} transform={`translate(34 ${52 + i * 30})`}>
          <T x="0" y="4">{name}</T>
          <line x1="56" x2="178" y1="0" y2="0" className="il-track" />
          <line x1="56" x2={56 + 122 * at} y1="0" y2="0" className="il-fill" />
          <g className="il-knob" style={{ '--from': `${-122 * at}px`, '--i': i }}><circle cx={56 + 122 * at} cy="0" r="6" /></g>
          <T x="252" y="4" anchor="end" className="il-strong">{value}</T>
        </g>
      ))}
    </>
  );
}

function Stream() {
  const books = [22, 75, 128];
  return (
    <>
      {books.map((y, i) => (
        <g key={y}>
          <rect x="14" y={y - 19} width="92" height="38" rx="6" className="il-card" />
          <T x="22" y={y + 4}>{`Book ${i + 1}`}</T>
          {[0, 1, 2, 3].map(j => (
            <rect
              key={j}
              x={98 - (14 + ((i * 7 + j * 9) % 24))}
              y={y - 14 + j * 7.4}
              width={14 + ((i * 7 + j * 9) % 24)}
              height="5"
              className={`il-level ${j < 2 ? 'il-ask' : 'il-bid'}`}
              style={{ '--i': i + j }}
            />
          ))}
          <path d={`M106 ${y} C 160 ${y}, 160 75, 214 75`} className="il-wire" />
          <path d={`M106 ${y} C 160 ${y}, 160 75, 214 75`} className="il-packets" style={{ '--i': i }} pathLength="100" />
        </g>
      ))}
      <circle cx="252" cy="75" r="50" className="il-halo" />
      <foreignObject x="212" y="20" width="80" height="112"><Watchdog /></foreignObject>
    </>
  );
}

function AlertReport() {
  return (
    <>
      <rect x="28" y="6" width="92" height="138" rx="12" className="il-card" />
      <rect x="58" y="12" width="32" height="4" rx="2" className="il-dim" />
      <g className="il-pop">
        <rect x="16" y="38" width="142" height="44" rx="9" className="il-telegram" />
        <circle cx="35" cy="60" r="10" className="il-telegram-dot" />
        <path d="M29 60 L41 55 L38 66 L35 62 Z" fill="#fff" />
        <T x="51" y="56" className="il-strong">Below target</T>
        <T x="51" y="71">Spread 178 bps</T>
      </g>
      <rect x="184" y="10" width="116" height="130" rx="6" className="il-card" />
      <T x="194" y="28" className="il-strong">Weekly report</T>
      {[44, 47, 45, 22, 46, 48, 47].map((h, i) => (
        <rect key={i} x={194 + i * 14} y={90 - h} width="9" height={h} className={`il-grow ${h < 30 ? 'il-ask' : 'il-bar'}`} style={{ '--i': i }} />
      ))}
      {[100, 110, 120].map((y, i) => <rect key={y} x="194" y={y} width={[96, 84, 56][i]} height="4" rx="2" className="il-dim" />)}
    </>
  );
}

function Evidence() {
  const rows = [['Spread', '150 bps', '178 bps', false], ['Depth', '$5,000', '$2,398', false], ['Uptime', '90%', '93.8%', true]];
  return (
    <>
      <rect x="20" y="8" width="280" height="134" rx="8" className="il-card" />
      <T x="150" y="30" anchor="middle">Agreed</T>
      <T x="226" y="30" anchor="middle">Measured</T>
      {rows.map(([name, agreed, measured, ok], i) => (
        <g key={name} transform={`translate(0 ${58 + i * 32})`}>
          <line x1="32" x2="288" y1="-20" y2="-20" className="il-rule" />
          <T x="34" y="4">{name}</T>
          <T x="150" y="4" anchor="middle">{agreed}</T>
          <T x="226" y="4" anchor="middle" className={ok ? 'il-ok' : 'il-bad'}>{measured}</T>
          <path d={ok ? 'M272 0 L276 4 L284 -5' : 'M273 -5 L283 5 M283 -5 L273 5'} className={`il-mark ${ok ? 'il-ok' : 'il-bad'}`} pathLength="1" style={{ '--i': i }} />
        </g>
      ))}
    </>
  );
}

function EarlyWarning() {
  return (
    <>
      <line x1="16" x2="304" y1="84" y2="84" className="il-target" />
      <T x="18" y="78">Depth target</T>
      <path d="M16 40 C 50 30, 70 46, 96 42 S 128 62, 142 84 S 190 124, 304 128" className="il-depth" pathLength="1" />
      <circle cx="142" cy="84" r="6" className="il-ping" />
      <circle cx="142" cy="84" r="4" className="il-hit" />
      <foreignObject x="146" y="18" width="40" height="56"><Watchdog alert /></foreignObject>
      <T x="190" y="42" className="il-strong">Watchdog barks</T>
      <line x1="268" x2="268" y1="111" y2="126" className="il-rule" />
      <T x="304" y="106" anchor="end">Community notices</T>
    </>
  );
}

function BoardReport() {
  return (
    <>
      <rect x="62" y="14" width="210" height="128" rx="6" className="il-card" opacity="0.5" transform="rotate(4 160 75)" />
      <rect x="50" y="8" width="220" height="134" rx="6" className="il-card" />
      <T x="64" y="28" className="il-strong">Executive summary</T>
      <Paw x={252} y={25} s={0.9} />
      <circle cx="96" cy="78" r="26" className="il-ring-track" />
      <circle cx="96" cy="78" r="26" className="il-ring" pathLength="100" transform="rotate(-90 96 78)" />
      <T x="96" y="82" anchor="middle" className="il-strong">92%</T>
      <T x="96" y="124" anchor="middle">Uptime</T>
      <path d="M142 92 L160 78 L176 84 L196 60 L214 68 L250 48" className="il-depth il-depth--ok" pathLength="1" />
      <line x1="142" x2="254" y1="100" y2="100" className="il-rule" />
      {[112, 122].map((y, i) => <rect key={y} x="142" y={y} width={[112, 78][i]} height="4" rx="2" className="il-dim" />)}
    </>
  );
}

const ART = { targets: Targets, stream: Stream, alerts: AlertReport, evidence: Evidence, early: EarlyWarning, board: BoardReport };

export default function Illustration({ name }) {
  const Art = ART[name];
  return <svg className="il" viewBox="0 0 320 150" fill="none" aria-hidden="true"><Art /></svg>;
}
