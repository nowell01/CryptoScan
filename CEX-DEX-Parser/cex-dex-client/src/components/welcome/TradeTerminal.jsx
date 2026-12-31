import { useEffect, useRef } from 'react';
import { AnimatePresence, useSpring, useTransform } from 'motion/react';
import * as m from 'motion/react-m';
import { FaTelegramPlane } from 'react-icons/fa';
import { TARGETS } from './marketSim';
import { useMarketSim } from './useMarketSim';
import { useActive, useMotionPrefs } from './MotionPrefs';
import OrderBook from './OrderBook';
import PriceChart from './PriceChart';
import TradeTape from './TradeTape';
import Watchdog from './Watchdog';
import './TradeTerminal.css';

const SPRING = { stiffness: 90, damping: 18, mass: 0.6 };
const usd = n => `$${Math.round(n).toLocaleString('en-US')}`;

const panel = {
  hidden: { opacity: 0, y: 26, scale: 0.96 },
  shown: { opacity: 1, y: 0, scale: 1, transition: { duration: 0.6, ease: [0.2, 0.7, 0.2, 1] } },
};

function Kpi({ label, value, target, ok }) {
  return (
    <div className={`term-kpi ${ok ? '' : 'is-bad'}`}>
      <span className="term-kpi__label">{label}</span>
      <strong className="term-kpi__value">{value}</strong>
      <span className="term-kpi__target">Target {target}</span>
    </div>
  );
}

/**
 * pointerX / pointerY: motion values in -0.5..0.5, driven by the hero.
 * onBreach: called when the simulated market goes in or out of target.
 * stressRef: receives the current market stress so the background can react without re-rendering.
 */
export default function TradeTerminal({ pointerX, pointerY, stressRef, onBreach, live = true, withDog = false }) {
  const ref = useRef(null);
  const { reduced } = useMotionPrefs();
  const active = useActive(ref) && live;
  const market = useMarketSim(active, reduced);
  const { bids, asks, kpi, trades, history, tick, stress, phase, alert } = market;

  const rotateY = useSpring(useTransform(pointerX, [-0.5, 0.5], [-15, -3]), SPRING);
  const rotateX = useSpring(useTransform(pointerY, [-0.5, 0.5], [9, 1]), SPRING);

  const lookX = useTransform(pointerX, [-0.5, 0.5], [-5, 5]);
  const lookY = useTransform(pointerY, [-0.5, 0.5], [-2, 4]);

  const depth = Math.min(kpi.bidDepth, kpi.askDepth);
  const spreadOk = kpi.spreadBps <= TARGETS.spreadBps;
  const depthOk = depth >= TARGETS.depthUsd;
  const breached = !spreadOk || !depthOk;

  useEffect(() => { stressRef.current = stress; }, [stress, stressRef]);
  useEffect(() => { onBreach?.(breached); }, [breached, onBreach]);

  return (
    <div className="term-scene" ref={ref}>
      <p className="visually-hidden">
        Illustration with simulated data: a trading terminal shows an order book losing its bids. Spread and depth
        fall outside their targets, and Liquidity Watchdog sends a Telegram alert.
      </p>
      <m.div
        className={`term ${breached ? 'is-breached' : ''}`}
        aria-hidden="true"
        style={reduced ? undefined : { rotateX, rotateY }}
        initial={reduced ? false : 'hidden'}
        animate="shown"
        variants={{ hidden: {}, shown: { transition: { delayChildren: 0.25, staggerChildren: 0.1 } } }}
      >
        {withDog && (
          <m.div className="term-dog" variants={panel}>
            <Watchdog alert={breached} lookX={lookX} lookY={lookY} />
          </m.div>
        )}
        <m.div className="term-bar" variants={panel}>
          <span className="term-pair">TOKEN/USDT</span>
          <span className="term-sim">Simulated data</span>
        </m.div>

        <m.div className="term-panel term-book" variants={panel}>
          <OrderBook bids={bids} asks={asks} mid={kpi.mid} />
          {phase === 'breach' && !reduced && <span className="term-scan" />}
        </m.div>

        <m.div className="term-panel term-chart" variants={panel}>
          <span className="term-title">Price and spread</span>
          <PriceChart history={history} tick={tick} breached={breached} />
        </m.div>

        <m.div className="term-panel term-tape" variants={panel}>
          <span className="term-title">Trades</span>
          <TradeTape trades={trades} />
        </m.div>

        <m.div className="term-kpis" variants={panel}>
          <Kpi label="Spread" value={`${Math.round(kpi.spreadBps)} bps`} target={`≤ ${TARGETS.spreadBps}`} ok={spreadOk} />
          <Kpi label="Depth" value={usd(depth)} target="≥ $5k" ok={depthOk} />
          <Kpi
            label="Uptime"
            value={`${kpi.uptime.toFixed(1)}%`}
            target={`≥ ${TARGETS.uptimePct}%`}
            ok={kpi.uptime >= TARGETS.uptimePct}
          />
        </m.div>

        <div className="term-alert-slot">
          <AnimatePresence initial={false}>
            {alert && (
              <m.div
                key="alert"
                className="term-alert"
                initial={{ opacity: 0, y: 40, scale: 0.9 }}
                animate={{ opacity: 1, y: 0, scale: 1, transition: { type: 'spring', stiffness: 260, damping: 22 } }}
                exit={{ opacity: 0, y: 16, transition: { duration: 0.3 } }}
              >
                <FaTelegramPlane className="term-alert__icon" />
                <div>
                  <strong>Liquidity Watchdog</strong>
                  <p>TOKEN/USDT is below target</p>
                  <p className="term-alert__detail">Bid depth {usd(kpi.bidDepth)} · Spread {Math.round(kpi.spreadBps)} bps</p>
                </div>
              </m.div>
            )}
          </AnimatePresence>
        </div>
      </m.div>
    </div>
  );
}
