import { useEffect, useRef } from 'react';
import { useInView, useMotionValue } from 'motion/react';
import KpiStage from './KpiStage';
import Reveal from './Reveal';
import { useMotionPrefs } from './MotionPrefs';
import './KpiScene.css';

const MODES = ['spread', 'depth', 'uptime'];
const PLAY_MS = 1800; // card version, once in view

function Copy({ kpi }) {
  return (
    <>
      <span className="welcome-card__tag">{kpi.label}</span>
      <h3 className="welcome-card__title">{kpi.title}</h3>
      <p className="welcome-card__text">{kpi.text}</p>
      <span className="welcome-card__example">{kpi.example}</span>
    </>
  );
}

/** Text for one KPI in the journey, beside the order-book panel. */
export function KpiCopy({ kpi, index, total }) {
  const id = `kpi-${MODES[index]}`;
  return (
    <section className="scene-body" aria-labelledby={id}>
      <div className={`scene-side ${index === 1 ? 'scene-side--right' : ''}`}>
        <p className="kpi-count">What we monitor, {index + 1} of {total}</p>
        <h2 className="guard-title" id={id}>{kpi.title}</h2>
        <p className="guard-lead">{kpi.text}</p>
        <p className="kpi-example">{kpi.example}</p>
      </div>
    </section>
  );
}

// Plain tween: Motion's animate() would add its whole DOM engine to the initial bundle.
function playTo1(value) {
  const from = value.get();
  let start;
  let frame = requestAnimationFrame(function tick(now) {
    start ??= now;
    const t = Math.min(1, (now - start) / PLAY_MS);
    value.set(from + (1 - from) * (1 - (1 - t) ** 3));
    if (t < 1) frame = requestAnimationFrame(tick);
  });
  return () => cancelAnimationFrame(frame);
}

function KpiCard({ kpi, mode }) {
  const ref = useRef(null);
  const { reduced } = useMotionPrefs();
  const inView = useInView(ref, { once: true, amount: 0.35 });
  const p = useMotionValue(reduced ? 1 : 0);

  useEffect(() => {
    if (reduced) {
      p.set(1);
      return undefined;
    }
    if (!inView || p.get() === 1) return undefined;
    return playTo1(p);
  }, [inView, reduced, p]);

  return (
    <article className="welcome-card" ref={ref}>
      <Copy kpi={kpi} />
      <KpiStage mode={mode} p={p} />
    </article>
  );
}

/** All KPIs as cards, for small screens and reduced motion. */
export default function KpiCards({ kpis, title, lead }) {
  return (
    <section className="welcome-section" aria-labelledby="kpis-title">
      <Reveal>
        <h2 className="welcome-section-title" id="kpis-title">{title}</h2>
        <p className="welcome-section-lead">{lead}</p>
      </Reveal>
      <div className="welcome-grid">
        {kpis.map((k, i) => <KpiCard key={k.label} kpi={k} mode={MODES[i]} />)}
      </div>
    </section>
  );
}
