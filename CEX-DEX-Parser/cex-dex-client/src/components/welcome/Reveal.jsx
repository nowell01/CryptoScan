import * as m from 'motion/react-m';
import { useScene } from './SceneContext';
import { useMotionPrefs } from './MotionPrefs';

const HIDDEN = { opacity: 0, y: 28 };
const SHOWN = { opacity: 1, y: 0 };

/** Fades content up: once on scroll in the page flow, or each time its frame arrives in the deck. */
export default function Reveal({ as = 'div', delay = 0, children, ...rest }) {
  const { reduced } = useMotionPrefs();
  const scene = useScene();
  const Tag = m[as];
  const trigger = scene
    ? { animate: scene.arrived ? SHOWN : HIDDEN }
    : { whileInView: SHOWN, viewport: { once: true, amount: 0.2 } };
  return (
    <Tag
      initial={reduced ? false : HIDDEN}
      {...trigger}
      transition={{ duration: 0.6, delay, ease: [0.2, 0.7, 0.2, 1] }}
      {...rest}
    >
      {children}
    </Tag>
  );
}
