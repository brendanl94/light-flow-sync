import { useEffect, useState } from 'react';
import './preview.css';

// A small TV on a wall, lit the way the highlighted option would light it. It follows
// the option under the focus, so the choices can be compared before one is saved.

const STRENGTH: Record<string, number> = { dim: 0.32, standard: 0.54, bright: 0.68, brighter: 0.84, brightest: 1 };
const GLOWS = ['a-average', 'a-dominant', 'b-average', 'b-dominant'];
const CUT_MS = 1700;

interface Props {
  colour: string;
  brightness: string;
  /** Set to show the picture cutting between two scenes and the light catching up. */
  response?: string;
}

export function SettingPreview({ colour, brightness, response }: Props) {
  const [second, setSecond] = useState(false);
  useEffect(() => {
    if (!response) return;
    // Stands still while the launcher is hidden or motion is reduced.
    const id = window.setInterval(() => {
      if (!document.hidden && !document.querySelector('.calm')) setSecond((s) => !s);
    }, CUT_MS);
    return () => window.clearInterval(id);
  }, [response]);

  const scene = response && second ? 'b' : 'a';
  const shown = scene + '-' + (colour === 'dominant' ? 'dominant' : 'average');
  return (
    <div className="pv" data-response={response} aria-hidden>
      <div className="pv-glows" style={{ opacity: STRENGTH[brightness] ?? STRENGTH.standard }}>
        {GLOWS.map((glow) => (
          <i key={glow} className={'pv-glow ' + glow + (glow === shown ? ' on' : '')} />
        ))}
      </div>
      <div className="pv-tv">
        <i className="pv-picture a" />
        <i className={'pv-picture b' + (scene === 'b' ? ' on' : '')} />
      </div>
    </div>
  );
}
