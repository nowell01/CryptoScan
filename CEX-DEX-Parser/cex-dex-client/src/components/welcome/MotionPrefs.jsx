import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { useInView } from 'motion/react';
import { useScene } from './SceneContext';

const MotionPrefsContext = createContext(null);

export function useMediaQuery(query) {
  const [matches, setMatches] = useState(() => window.matchMedia(query).matches);
  useEffect(() => {
    const mql = window.matchMedia(query);
    const update = () => setMatches(mql.matches);
    update();
    mql.addEventListener('change', update);
    return () => mql.removeEventListener('change', update);
  }, [query]);
  return matches;
}

/** `scrollRef` is the element that scrolls: the welcome page, not the window. */
export function MotionPrefsProvider({ scrollRef, children }) {
  const reduced = useMediaQuery('(prefers-reduced-motion: reduce)');
  const value = useMemo(() => ({ reduced, scrollRef }), [reduced, scrollRef]);
  return <MotionPrefsContext.Provider value={value}>{children}</MotionPrefsContext.Provider>;
}

export const useMotionPrefs = () => useContext(MotionPrefsContext);

/** True while continuous animation inside `ref` should run. */
export function useActive(ref) {
  const { reduced } = useMotionPrefs();
  const scene = useScene();
  const inView = useInView(ref);
  const [tabVisible, setTabVisible] = useState(!document.hidden);
  useEffect(() => {
    const update = () => setTabVisible(!document.hidden);
    document.addEventListener('visibilitychange', update);
    return () => document.removeEventListener('visibilitychange', update);
  }, []);
  return !reduced && (scene?.live ?? true) && inView && tabVisible;
}
