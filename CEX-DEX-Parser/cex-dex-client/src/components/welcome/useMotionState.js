import { useCallback, useSyncExternalStore } from 'react';

/**
 * React state derived from a motion value; re-renders only when `select(value)` changes.
 * Preferred over useMotionValueEvent + setState, which can miss a change while it resubscribes.
 * `select` must return a primitive.
 */
export function useMotionState(motionValue, select) {
  const subscribe = useCallback(notify => motionValue.on('change', notify), [motionValue]);
  return useSyncExternalStore(subscribe, () => select(motionValue.get()));
}
