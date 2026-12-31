import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useMotionValue, useScroll, useSpring, useTransform } from 'motion/react';
import * as m from 'motion/react-m';
import { FaTelegramPlane } from 'react-icons/fa';
import KpiStage from './KpiStage';
import TradeTerminal from './TradeTerminal';
import Watchdog from './Watchdog';
import { DepthWall, World } from './World';
import { SceneContext } from './SceneContext';
import { GAP, along, clamp, locate, placeScenes, smooth } from './timeline';
import { useMotionPrefs } from './MotionPrefs';
import { useMotionState } from './useMotionState';
import './Journey.css';

const DOG = { w: 380, h: 515 };
const PEEK = 0.7; // share of the dog visible above whatever it sits behind
const HERO = 0;
const GUARD = 1;
const KPI = 2; // spread, depth and uptime are scenes 2, 3 and 4
const PAN_FROM = 4; // from uptime onwards the camera pans sideways past everything
const MODES = ['spread', 'depth', 'uptime'];
const SCROLL_SPRING = { stiffness: 140, damping: 30, mass: 0.5, restDelta: 0.0005 };

/** Resting place of every actor in every scene, in pixels. */
function choreograph({ w, h, termH, panelH }) {
  const content = Math.min(w - 128, 1200);
  const left = (w - content) / 2;
  const right = left + content;
  const small = 0.42 * Math.min(1, h / 820);
  const perch = (x, top, s = small) => ({ x, y: top + (1 - PEEK) * DOG.h * s, s });

  const termW = Math.min(600, content * 0.52);
  const term = { x: right - termW, y: (h - termH) / 2 + 58, w: termW };
  const heroWall = Math.min(0.05 * h, Math.max(8, (h - term.y - termH - 12) / 2)); // stays below the terminal
  const panelTop = h * 0.945 - panelH;
  const panelRight = right - 240;
  const panelLeft = left + 240;
  const below = h + 40;
  const cards = h * 0.42;

  return {
    term,
    dog: [
      perch(term.x + termW * 0.5, term.y),
      { x: left + content * 0.75, y: h + 8, s: Math.min(1.05, (h * 0.8) / DOG.h) },
      perch(panelRight, panelTop),
      perch(panelLeft, panelTop),
      perch(panelRight, panelTop),
      perch(left + content * 0.85, cards),
      perch(left + content * 0.8, cards),
      perch(left + content * 0.84, h * 0.46, small * 1.15),
    ],
    panel: [
      { x: panelRight, y: below },
      { x: panelRight, y: below },
      { x: panelRight, y: panelTop },
      { x: panelLeft, y: panelTop },
      { x: panelRight, y: panelTop },
      { x: panelRight - w, y: panelTop },
      { x: panelRight - w, y: panelTop },
      { x: panelRight - w, y: panelTop },
    ],
    wallMid: [0.5, 0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5].map((f, i) => (i === GUARD ? left + content * 0.75 : w * f)),
    wallBase: [heroWall, ...[0.05, 0.03, 0.03, 0.03, 0.03, 0.03, 0.06].map(f => f * h)],
    wallPeak: [heroWall, ...[0.36, 0.02, 0.02, 0.02, 0.02, 0.02, 0.07].map(f => f * h)],
    wallSpan: Math.max(190, content * 0.21),
  };
}

function useSize(ref, fallback) {
  const [size, setSize] = useState(fallback);
  useEffect(() => {
    const el = ref.current;
    const update = () => setSize(prev => {
      const next = { w: el.offsetWidth, h: el.offsetHeight };
      return prev.w === next.w && prev.h === next.h ? prev : next;
    });
    update();
    const observer = new ResizeObserver(update);
    observer.observe(el);
    return () => observer.disconnect();
  }, [ref]);
  return size;
}

/**
 * Text of one scene. Early scenes fade around the moving actors; from PAN_FROM on, scenes slide
 * past at camera speed, so there is always something on stage.
 */
function Scene({ scene, index, isLast, width, position, onFocus, children }) {
  const isFirst = index === 0;
  const panIn = index > PAN_FROM;
  const panOut = index >= PAN_FROM && !isLast;
  const inTime = GAP * (panIn ? 1 : 0.42);
  const outTime = GAP * (panOut ? 1 : 0.42);
  const enterAt = v => (isFirst ? 1 : clamp((v - scene.start + inTime) / inTime));
  const exitAt = v => (isLast ? 0 : clamp((v - scene.end) / outTime));
  const away = v => ({ before: 1 - smooth(enterAt(v)), after: smooth(exitAt(v)) });
  const opacity = useTransform(position, v => {
    const { before, after } = away(v);
    return (panIn ? 1 : 1 - before) * (panOut ? 1 : 1 - after);
  });
  const x = useTransform(position, v => {
    const { before, after } = away(v);
    return (panIn ? width * before : 0) - (panOut ? width * after : 0);
  });
  const y = useTransform(position, v => {
    const { before, after } = away(v);
    return (panIn ? 0 : 70 * before) - (panOut ? 0 : 70 * after);
  });
  const p = useTransform(position, v => clamp((v - scene.start) / ((scene.end - scene.start) * 0.85)));
  const live = useMotionState(position, v => enterAt(v) > 0 && exitAt(v) < 1);
  const arrived = useMotionState(position, v => enterAt(v) > 0.25 && exitAt(v) < 1);
  const context = useMemo(() => ({ live, arrived, p }), [live, arrived, p]);

  return (
    <m.div className={`scene ${live ? '' : 'is-off'}`} style={{ opacity, x, y }} onFocus={onFocus}>
      <SceneContext.Provider value={context}>{children}</SceneContext.Provider>
    </m.div>
  );
}

/**
 * One continuous scene: the backdrop, the dog, the terminal and the order book stay on stage and
 * move as you scroll, while the text of each section comes and goes around them.
 * scenes: [{ id, label, hold, content }]; the order must match `choreograph`.
 */
export default function Journey({ scenes: list, hud }) {
  const ref = useRef(null);
  const viewRef = useRef(null);
  const termRef = useRef(null);
  const panelRef = useRef(null);
  const stressRef = useRef(0);
  const alarmRef = useRef(0);
  const { scrollRef } = useMotionPrefs();

  const { scenes, total } = useMemo(() => placeScenes(list.map(s => s.hold)), [list]);
  const view = useSize(viewRef, { w: window.innerWidth, h: window.innerHeight });
  const termSize = useSize(termRef, { w: 600, h: 510 });
  const panelSize = useSize(panelRef, { w: 480, h: 580 });
  const plan = useMemo(
    () => choreograph({ w: view.w, h: view.h, termH: termSize.h, panelH: panelSize.h }),
    [view, termSize.h, panelSize.h],
  );

  const { scrollYProgress } = useScroll({ container: scrollRef, target: ref, offset: ['start start', 'end end'] });
  const progress = useSpring(scrollYProgress, SCROLL_SPRING); // turns wheel steps into a glide
  const position = useTransform(progress, v => clamp(v) * total);

  const current = useMotionState(position, v => {
    const { i, t } = locate(scenes, v);
    return t > 0.5 ? i + 1 : i;
  });

  // Guard scene: the bids drain, then come back while travelling to the next scene.
  const guard = scenes[GUARD];
  const guardAt = v => clamp((v - guard.start) / ((guard.end - guard.start) * 0.85));
  const drainAt = v => smooth(clamp((guardAt(v) - 0.2) / 0.46)) * (1 - smooth(clamp((v - guard.end) / (GAP * 0.7))));
  const barking = useMotionState(position, v => guardAt(v) >= 0.66 && v < guard.end + GAP * 0.25);
  const [heroBreach, setHeroBreach] = useState(false);
  const alert = barking || (current === HERO && heroBreach);
  useEffect(() => { alarmRef.current = barking ? 1 : 0; }, [barking]);

  // Dog
  const pointerX = useMotionValue(0);
  const pointerY = useMotionValue(0);
  const lookX = useSpring(useTransform(pointerX, [-0.5, 0.5], [-5, 5]), { stiffness: 120, damping: 18 });
  const lookY = useSpring(useTransform(pointerY, [-0.5, 0.5], [-2, 4]), { stiffness: 120, damping: 18 });
  const dogX = useTransform(position, v => along(scenes, plan.dog.map(d => d.x), v) - DOG.w / 2);
  const dogY = useTransform(position, v => {
    const { i, t } = locate(scenes, v);
    const hop = i >= KPI ? view.h * 0.06 * Math.sin(Math.PI * smooth(t)) : 0;
    return along(scenes, plan.dog.map(d => d.y), v) - DOG.h - hop;
  });
  const dogScale = useTransform(position, v => along(scenes, plan.dog.map(d => d.s), v));

  // Terminal: tips forward and sinks behind the wall when leaving the hero
  const tip = useTransform(position, v => smooth(clamp((v - scenes[HERO].end) / GAP)));
  const termY = useTransform(tip, t => t * view.h * 0.75);
  const termTilt = useTransform(tip, t => t * 50);
  const termOpacity = useTransform(tip, t => clamp((1 - t) * 2.2));
  const termLive = useMotionState(position, v => v < scenes[GUARD].start);

  useEffect(() => { if (!termLive) stressRef.current = 0; }, [termLive]);

  // Order-book panel: rises out of the wall, glides across, then passes out of view with the pan
  const panelX = useTransform(position, v => along(scenes, plan.panel.map(s => s.x), v) - 240);
  const panelY = useTransform(position, v => along(scenes, plan.panel.map(s => s.y), v));
  const mode = useMotionState(position, v => {
    const { i, t } = locate(scenes, v);
    return MODES[Math.min(2, Math.max(0, i - KPI + (t > 0.5 ? 1 : 0)))];
  });
  // Plays forward while a scene holds, and unwinds before the panel changes to the next measurement.
  const panelP = useTransform(position, v => {
    const { i, t } = locate(scenes, v);
    if (i < KPI) return 0;
    if (i > KPI + 2) return 1;
    const played = clamp((v - scenes[i].start) / ((scenes[i].end - scenes[i].start) * 0.8));
    return i < KPI + 2 ? played * (1 - smooth(clamp(t / 0.45))) : played;
  });
  const beam = useTransform(position, v => {
    const { i, t } = locate(scenes, v);
    if (i < KPI || i > KPI + 2) return 0;
    const arrive = clamp((v - scenes[i].start + 0.12) / 0.25);
    return arrive * (1 - clamp(t / 0.3));
  });

  const getWall = useCallback(() => {
    const v = position.get();
    return {
      mid: along(scenes, plan.wallMid, v),
      span: plan.wallSpan,
      base: along(scenes, plan.wallBase, v),
      peak: along(scenes, plan.wallPeak, v),
      drain: Math.max(drainAt(v), v < scenes[HERO].end + GAP ? stressRef.current * 0.7 * (1 - tip.get()) : 0),
    };
  }, [scenes, plan, position, tip]); // eslint-disable-line react-hooks/exhaustive-deps

  const goTo = index => {
    const screen = scrollRef.current.clientHeight;
    scrollRef.current.scrollTo({ top: ref.current.offsetTop + scenes[index].start * screen });
  };
  const onPointerMove = e => {
    if (e.pointerType !== 'mouse') return;
    pointerX.set(e.clientX / view.w - 0.5);
    pointerY.set(e.clientY / view.h - 0.5);
  };

  return (
    <div className="journey" ref={ref} style={{ height: `${(total + 1) * 100}vh` }}>
      {list.map((s, i) => (
        <span key={s.id} id={s.id} className="journey-anchor" style={{ top: `${scenes[i].start * 100}vh` }} />
      ))}
      <div className="journey-view" ref={viewRef} onPointerMove={onPointerMove}>
        <World progress={progress} stressRef={stressRef} alarmRef={alarmRef} />

        <m.div className="actor actor-dog" style={{ x: dogX, y: dogY, scale: dogScale }} aria-hidden="true">
          <span className="dog-rings">{[0, 1, 2].map(i => <i key={i} className={barking ? 'is-on' : ''} style={{ '--i': i }} />)}</span>
          <Watchdog alert={alert} lookX={lookX} lookY={lookY} />
          <div className={`guard-bubble ${barking ? 'is-on' : ''}`}><FaTelegramPlane /><span>Bid depth is below target</span></div>
        </m.div>

        <m.div
          className={`actor actor-term ${termLive ? '' : 'is-off'}`}
          ref={termRef}
          style={{ left: plan.term.x, top: plan.term.y, width: plan.term.w, y: termY, rotateX: termTilt, opacity: termOpacity, transformPerspective: 1400 }}
        >
          <TradeTerminal pointerX={pointerX} pointerY={pointerY} stressRef={stressRef} onBreach={setHeroBreach} live={termLive} />
        </m.div>

        <m.div className="actor actor-panel" ref={panelRef} style={{ x: panelX, y: panelY }}>
          <KpiStage mode={mode} p={panelP} />
          <m.span className={`panel-beam panel-beam--${mode}`} style={{ opacity: beam }} aria-hidden="true" />
        </m.div>

        <DepthWall getWall={getWall} />

        {list.map((s, i) => (
          <Scene
            key={s.id}
            scene={scenes[i]}
            index={i}
            width={view.w}
            isLast={i === list.length - 1}
            position={position}
            // Every scene stays in the tab order, so travel to one when focus lands in it.
            onFocus={() => { if (i !== current) goTo(i); }}
          >
            {s.content}
          </Scene>
        ))}

        {hud(current > 0, alert)}
        <nav className="journey-nav" aria-label="Page sections">
          {list.map((s, i) => (
            <button
              key={s.id}
              type="button"
              className={i === current ? 'is-current' : ''}
              aria-current={i === current ? 'true' : undefined}
              onClick={() => goTo(i)}
            >
              <span>{s.label}</span>
            </button>
          ))}
        </nav>
      </div>
    </div>
  );
}
