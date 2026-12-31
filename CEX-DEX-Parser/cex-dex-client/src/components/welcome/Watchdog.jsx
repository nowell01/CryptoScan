import { useId } from 'react';
import { useMotionValue, useTransform } from 'motion/react';
import * as m from 'motion/react-m';
import './Watchdog.css';

// Drawn as one half and mirrored around x = 120.
function Half({ fur, look }) {
  return (
    <>
      <path className="dog-body" d="M120 150 L156 150 L186 206 L200 244 L120 244 Z" />
      <g className="dog-ear">
        <path d="M140 80 L170 6 L188 88 L164 100 Z" fill={fur} />
        <path className="dog-ear-in" d="M152 80 L169 30 L177 86 L163 92 Z" />
      </g>
      <path d="M120 68 L142 74 L168 94 L172 124 L157 152 L146 184 L134 198 L120 200 Z" fill={fur} />
      <path className="dog-plane" d="M120 104 L132 128 L140 160 L146 184 L134 198 L120 200 Z" />
      <path className="dog-line" d="M120 68 L120 104 L134 112 L168 94 M157 152 L140 160 M134 112 L132 128" />
      <path className="dog-brow" d="M134 101 L147 96 L144 105 Z" />
      <path className="dog-socket" d="M132 116 L160 108 L155 123 L138 127 Z" />
      <m.g style={look}><circle className="dog-eye" cx="146" cy="117.5" r="4.6" /></m.g>
    </>
  );
}

/** Liquidity Watchdog's guard dog. `lookX` / `lookY` are optional motion values, in SVG units. */
export default function Watchdog({ alert = false, lookX, lookY, className = '' }) {
  const id = useId();
  const fur = `url(#${id})`;
  const ahead = useMotionValue(0);
  const mirroredX = useTransform(lookX ?? ahead, x => -x); // the left eye is drawn flipped
  return (
    <svg className={`dog ${alert ? 'is-alert' : ''} ${className}`} viewBox="30 0 180 244" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id={id} x1="120" y1="0" x2="120" y2="210" gradientUnits="userSpaceOnUse">
          <stop stopColor="#4a1c78" />
          <stop offset="1" stopColor="#1b1026" />
        </linearGradient>
      </defs>
      <path className="dog-jaw" d="M106 194 L134 194 L130 212 L120 217 L110 212 Z" />
      <Half fur={fur} look={{ x: lookX, y: lookY }} />
      <g transform="matrix(-1 0 0 1 240 0)"><Half fur={fur} look={{ x: mirroredX, y: lookY }} /></g>
      <path className="dog-nose" d="M106 170 L134 170 L129 183 L120 188 L111 183 Z" />
      <path className="dog-line" d="M120 188 L120 200" />
    </svg>
  );
}
