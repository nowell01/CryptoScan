import { useEffect, useState } from 'react';
import { createBreachFrame, createMarket, step } from './marketSim';

export const TICK_MS = 500;

export function useMarketSim(active, reduced) {
  const [market, setMarket] = useState(() => (reduced ? createBreachFrame() : createMarket()));

  useEffect(() => {
    if (!active) return undefined;
    const id = setInterval(() => setMarket(step), TICK_MS);
    return () => clearInterval(id);
  }, [active]);

  return market;
}
