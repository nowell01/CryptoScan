// The journey is measured in screens of scrolling. Scenes hold still, and everything moves in the gaps between.
export const GAP = 0.85;

export const clamp = v => Math.min(1, Math.max(0, v));
export const mix = (from, to, t) => from + (to - from) * t;
export const smooth = v => v * v * v * (v * (v * 6 - 15) + 10);

export function placeScenes(holds) {
  let at = 0;
  const scenes = holds.map(hold => {
    const start = at;
    at = start + hold + GAP;
    return { start, end: start + hold };
  });
  return { scenes, total: at - GAP };
}

/** Where `v` is: resting in scene `i` (t = 0) or travelling from `i` to `i + 1` (0 < t < 1). */
export function locate(scenes, v) {
  let i = scenes.length - 1;
  while (i > 0 && v < scenes[i].start) i--;
  const last = i === scenes.length - 1;
  return { i, t: last ? 0 : clamp((v - scenes[i].end) / GAP) };
}

/** Eased value of a per-scene list at `v`. */
export function along(scenes, values, v) {
  const { i, t } = locate(scenes, v);
  return t === 0 ? values[i] : mix(values[i], values[i + 1], smooth(t));
}
