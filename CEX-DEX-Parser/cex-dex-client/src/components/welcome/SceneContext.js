import { createContext, useContext } from 'react';

export const SceneContext = createContext(null);

/** `{ live, arrived, p }` inside a scene of the journey, or null in the normal page flow. */
export const useScene = () => useContext(SceneContext);
