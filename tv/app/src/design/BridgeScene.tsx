import type { CSSProperties } from 'react';
import './bridge-scene.css';

export type BridgePhase = 'idle' | 'ready' | 'waiting';
export type BridgeModel = 'v2' | 'pro';

// BSB003 is the Pro; every other or missing id gets the common square bridge.
export function bridgeModel(modelId?: string): BridgeModel {
  return modelId?.trim().toUpperCase() === 'BSB003' ? 'pro' : 'v2';
}

// Light on a wall facing plane angle phi (degrees, y down), lit from the front left.
const light = (phi: number) => ((1 + Math.cos(((phi - 186) * Math.PI) / 180)) / 2).toFixed(3);
// Each facet blends from the light at its left edge to its right edge, so
// neighbours meet at the same shade and the seams disappear.
const shade = (phi: number, half: number) => ({ '--k1': light(phi + half), '--k2': light(phi - half) });

type Wall = { sx: number; sy: number; phi: number; edge?: boolean };

const CORNER_HALF = 11.25;
const BUTTON_HALF = 12;

// Only the walls the camera can see (normals from about 22° to 225°), so the
// body is solid without drawing the back half.
const WALLS: Wall[] = [
  ...[33.75, 56.25, 78.75].map((phi) => ({ sx: 1, sy: 1, phi })),
  { sx: 0, sy: 1, phi: 90, edge: true },
  ...[101.25, 123.75, 146.25, 168.75].map((phi) => ({ sx: -1, sy: 1, phi })),
  { sx: -1, sy: 0, phi: 180, edge: true },
  ...[191.25, 213.75].map((phi) => ({ sx: -1, sy: -1, phi })),
];

// Button side: eight facets of 24° covering the visible half and a bit.
const BUTTON_SIDE = [38, 62, 86, 110, 134, 158, 182, 206];

const vars = (v: Record<string, string | number>) => v as CSSProperties;

// A bridge drawn with CSS 3D: faceted walls give the body and the button real
// sides, the button sinks into the body, and a pad comes down to press it.
export function BridgeScene({ phase, model = 'v2' }: { phase: BridgePhase; model?: BridgeModel }) {
  return (
    <div className={`bs bs-${phase} bs-${model}`} aria-hidden>
      <i className="bs-glow" />
      <i className="bs-floor" />
      <div className="bs-float">
        <div className="bs-tilt">
          {WALLS.map((w) => (
            <i
              key={w.phi}
              className={'bs-wall' + (w.edge ? ' bs-wall-edge' : '')}
              style={vars({ '--sx': w.sx, '--sy': w.sy, '--a': `${w.phi - 90}deg`, ...shade(w.phi, w.edge ? 0 : CORNER_HALF) })}
            />
          ))}
          <i className="bs-top" />
          <i className="bs-halo" />
          <i className="bs-ring" />
          <i className="bs-ripple" />
          <i className="bs-ripple bs-ripple-2" />
          <i className="bs-led bs-led-1" />
          <i className="bs-led bs-led-2" />
          <i className="bs-led bs-led-3" />
          <div className="bs-btn">
            {BUTTON_SIDE.map((phi) => (
              <i key={phi} className="bs-btn-side" style={vars({ '--a': `${phi - 90}deg`, ...shade(phi, BUTTON_HALF) })} />
            ))}
            <i className="bs-btn-cap" />
          </div>
          <i className="bs-pad" />
        </div>
      </div>
    </div>
  );
}
