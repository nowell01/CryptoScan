import { useRef } from 'react';
import { useMotionValue, useScroll, useTransform } from 'motion/react';
import * as m from 'motion/react-m';
import { FaTelegramPlane } from 'react-icons/fa';
import Watchdog from './Watchdog';
import { useScene } from './SceneContext';
import { useMotionPrefs } from './MotionPrefs';
import { useMotionState } from './useMotionState';

const STATES = [
  { title: 'It watches', text: 'Live order books, sampled once a second, around the clock.' },
  { title: 'It notices', text: 'Bids thin out, the spread widens, targets slip.' },
  { title: 'It barks', text: 'A sustained breach sends a private Telegram alert.' },
];
const stateAt = v => (v < 0.34 ? 0 : v < 0.66 ? 1 : 2);

const PER_SIDE = 11;
const BARS = Array.from({ length: PER_SIDE * 2 }, (_, i) => {
  const isBid = i < PER_SIDE;
  const fromMid = isBid ? PER_SIDE - 1 - i : i - PER_SIDE;
  return { isBid, full: 0.2 + 0.066 * fromMid + 0.05 * Math.sin(i * 2.3) };
});

function Bar({ p, isBid, full }) {
  const scaleY = useTransform(p, [0.2, 0.66], [full, full * (isBid ? 0.16 : 0.82)]);
  return (
    <span className={`guard-bar guard-bar--${isBid ? 'bid' : 'ask'}`}>
      <m.span style={{ scaleY }} />
    </span>
  );
}

function Copy({ state }) {
  return (
    <>
      <h2 className="guard-title" id="guard-title">Meet your Liquidity Watchdog</h2>
      <p className="guard-lead">It sits between your token and a market maker who stops delivering.</p>
      <ol className="guard-states">
        {STATES.map((s, i) => (
          <li key={s.title} className={`${i === state ? 'is-current' : ''} ${i === 2 ? 'is-alarm' : ''}`}>
            <strong>{s.title}</strong>
            {s.text}
          </li>
        ))}
      </ol>
    </>
  );
}

function FullScene({ p }) {
  const state = useMotionState(p, stateAt);
  // The dog looks around while on watch, then locks on to the bids.
  const lookX = useTransform(p, [0, 0.15, 0.3, 0.45], [4, -3, 4, -4]);
  const lookY = useTransform(p, [0.3, 0.45], [0, 3]);
  const alarm = state === 2;

  return (
    <div className="guard">
      <div>
        <Copy state={state} />
      </div>
      <div className={`guard-art ${alarm ? 'is-alarm' : ''}`} aria-hidden="true">
        {[0, 1, 2].map(i => <span key={i} className="guard-ring" style={{ '--i': i }} />)}
        <Watchdog alert={alarm} lookX={lookX} lookY={lookY} />
        <div className="guard-book">{BARS.map((b, i) => <Bar key={i} p={p} {...b} />)}</div>
        <span className="guard-label guard-label--bid">Bids</span>
        <span className="guard-label guard-label--ask">Asks</span>
        <div className="guard-bubble"><FaTelegramPlane /><span>Bid depth is below target</span></div>
      </div>
    </div>
  );
}

function FlowScene() {
  const ref = useRef(null);
  const { reduced, scrollRef } = useMotionPrefs();
  const { scrollYProgress } = useScroll({ container: scrollRef, target: ref, offset: ['start 60%', 'end 90%'] });
  const finished = useMotionValue(1);
  return (
    <section className="welcome-section" ref={ref} aria-labelledby="guard-title">
      <FullScene key={String(reduced)} p={reduced ? finished : scrollYProgress} />
    </section>
  );
}

/** Text for the journey, where the dog and the wall are already on stage. */
export function GuardCopy() {
  const { p } = useScene();
  const state = useMotionState(p, stateAt);
  return (
    <section className="scene-body" aria-labelledby="guard-title">
      <div className="scene-side scene-side--guard"><Copy state={state} /></div>
    </section>
  );
}

export default FlowScene;
