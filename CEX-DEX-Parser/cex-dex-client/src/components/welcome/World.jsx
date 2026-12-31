import { useEffect, useRef } from 'react';
import { mix } from './timeline';
import { useActive } from './MotionPrefs';

const RIDGES = 13;
const CANDLES = 170;
const CANDLE_GAP = 30;

// One long price history that scrolls past behind the whole page, with a sell-off early on.
const HISTORY = (() => {
  let seed = 11;
  const rnd = () => {
    seed = (seed * 16807) % 2147483647;
    return seed / 2147483647;
  };
  let price = 0.55;
  return Array.from({ length: CANDLES }, (_, i) => {
    const target = 0.55 - 0.42 * Math.exp(-(((i - 58) / 11) ** 2)) + 0.12 * Math.sin(i / 13);
    const open = price;
    price += (target - price) * 0.35 + (rnd() - 0.5) * 0.11;
    const close = price;
    return { open, close, high: Math.max(open, close) + rnd() * 0.05, low: Math.min(open, close) - rnd() * 0.05 };
  });
})();

const PURPLE = [155, 48, 255];
const MAGENTA = [224, 64, 251];
const RED = [255, 82, 82];
const rgb = (a, b, t) => `rgb(${a.map((c, i) => Math.round(mix(c, b[i], t))).join(',')})`;

/** Shared canvas plumbing: sizing, pixel ratio, and a loop that only runs while visible. */
function useCanvas(draw, active) {
  const ref = useRef(null);
  const drawRef = useRef(draw);
  drawRef.current = draw;
  const clock = useRef(0);

  useEffect(() => {
    const canvas = ref.current;
    const ctx = canvas.getContext('2d');
    let size = { w: 0, h: 0 };
    let frame = 0;
    let last = 0;
    const paint = dt => {
      if (!size.w || !size.h) return;
      ctx.clearRect(0, 0, size.w, size.h);
      drawRef.current(ctx, size, clock.current, dt);
      ctx.globalAlpha = 1;
    };
    const resize = () => {
      const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
      size = { w: canvas.clientWidth, h: canvas.clientHeight };
      canvas.width = size.w * dpr;
      canvas.height = size.h * dpr;
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      paint(0);
    };
    const loop = now => {
      const dt = Math.min(0.05, (now - (last || now)) / 1000);
      last = now;
      clock.current += dt;
      paint(dt);
      frame = requestAnimationFrame(loop);
    };
    resize();
    const observer = new ResizeObserver(resize);
    observer.observe(canvas);
    if (active) frame = requestAnimationFrame(loop);
    return () => {
      cancelAnimationFrame(frame);
      observer.disconnect();
    };
  }, [active]);
  return ref;
}

/**
 * The backdrop for the whole page: a candle chart and a liquidity landscape that travel with the scroll.
 * `progress` is a 0..1 motion value; `stressRef` / `alarmRef` hold 0..1 numbers.
 */
export function World({ progress, stressRef, alarmRef }) {
  const wrap = useRef(null);
  const active = useActive(wrap);
  const eased = useRef({ stress: 0, alarm: 0 });

  const ref = useCanvas((ctx, { w, h }, time, dt) => {
    const e = eased.current;
    const k = Math.min(1, dt * 2.5);
    e.stress += ((stressRef?.current ?? 0) - e.stress) * k;
    e.alarm += ((alarmRef?.current ?? 0) - e.alarm) * k;
    const at = progress.get();

    // Candles
    const travel = Math.max(0, CANDLES * CANDLE_GAP - w) * at;
    const top = h * 0.1;
    const range = h * 0.5;
    const yOf = p => top + (1 - p) * range;
    const first = Math.max(0, Math.floor(travel / CANDLE_GAP) - 1);
    for (let i = first; i < CANDLES; i++) {
      const x = i * CANDLE_GAP - travel + 10;
      if (x > w + CANDLE_GAP) break;
      const c = HISTORY[i];
      const up = c.close >= c.open;
      ctx.globalAlpha = 0.13;
      ctx.fillStyle = up ? '#00E676' : '#FF5252';
      ctx.fillRect(x + 5, yOf(c.high), 1.5, (c.high - c.low) * range);
      ctx.fillRect(x, yOf(Math.max(c.open, c.close)), 11, Math.max(2, Math.abs(c.close - c.open) * range));
    }

    // Liquidity landscape
    const stroke = ctx.createLinearGradient(0, 0, w, 0);
    stroke.addColorStop(0, rgb(PURPLE, RED, e.alarm));
    stroke.addColorStop(1, rgb(MAGENTA, RED, e.alarm));
    ctx.strokeStyle = stroke;
    ctx.fillStyle = '#0D0D0D';
    const swell = Math.min(h, w);
    const gap = Math.max(6, w / 90);
    const drift = at * 9;
    for (let l = 0; l < RIDGES; l++) {
      const near = l / (RIDGES - 1);
      const base = h * (0.62 + 0.4 * near * near);
      const amp = swell * (0.07 + 0.1 * near);
      const shift = drift * (0.4 + near); // near ridges pass faster than far ones
      ctx.beginPath();
      ctx.moveTo(0, h);
      for (let x = 0; x <= w + gap; x += gap) {
        const u = (x / w) * 2 - 1;
        const side = 1 - 0.6 * e.stress * (0.5 - 0.5 * Math.tanh(u * 5)); // bids are on the left
        const wall = (0.35 + 0.65 * u * u) * side;
        const wave =
          0.6 + 0.26 * Math.sin(u * 5 + l * 0.7 + shift + time * 0.3) + 0.14 * Math.sin(u * 13 - l * 1.3 + shift * 1.7 + time * 0.5);
        ctx.lineTo(x, base - wall * wave * amp);
      }
      ctx.lineTo(w, h);
      ctx.closePath();
      ctx.globalAlpha = 0.72;
      ctx.fill();
      ctx.globalAlpha = 0.08 + 0.3 * near;
      ctx.lineWidth = 0.6 + near * 0.8;
      ctx.stroke();
    }
  }, active);

  return (
    <div className="world" ref={wrap} aria-hidden="true">
      <canvas ref={ref} />
    </div>
  );
}

/**
 * The order-book wall along the bottom of the screen, in front of the dog.
 * `getWall()` returns { mid, span, base, peak, drain } in pixels (drain 0..1).
 */
export function DepthWall({ getWall }) {
  const wrap = useRef(null);
  const active = useActive(wrap);
  const ref = useCanvas((ctx, { w, h }, time) => {
    const { mid, span, base, peak, drain } = getWall();
    const bar = 20;
    const tall = base + peak;
    const paint = (color, glow) => {
      const g = ctx.createLinearGradient(0, h - tall, 0, h);
      g.addColorStop(0, glow);
      g.addColorStop(1, 'rgba(13,13,13,0.96)');
      return { color, fill: g };
    };
    const bids = paint('#00E676', '#0c5a35');
    const asks = paint('#FF5252', '#6b2626');
    const count = Math.ceil(w / bar) + 1;
    for (let i = -count; i < count; i++) {
      const x = mid + i * bar;
      if (x < -bar || x > w) continue;
      const isBid = i < 0;
      const d = (Math.abs(i + 0.5) * bar) / span;
      const bump = d < 1 ? 0.12 + 0.88 * d ** 0.9 : Math.exp((1 - d) * 1.7);
      const flicker = 0.9 + 0.1 * Math.sin(i * 2.4 + time * (1.1 + (Math.abs(i) % 5) * 0.23));
      const height = (base + peak * bump) * flicker * (isBid ? 1 - 0.84 * drain : 1 - 0.15 * drain);
      const side = isBid ? bids : asks;
      ctx.fillStyle = '#0D0D0D';
      ctx.fillRect(x, h - height, bar - 4, height);
      ctx.fillStyle = side.fill;
      ctx.fillRect(x, h - height, bar - 4, height);
      ctx.globalAlpha = 0.85;
      ctx.fillStyle = side.color;
      ctx.fillRect(x, h - height, bar - 4, 2);
      ctx.globalAlpha = 1;
    }
  }, active);
  return <div className="wall" ref={wrap} aria-hidden="true"><canvas ref={ref} /></div>;
}
