import { useEffect, useRef, type ButtonHTMLAttributes, type ReactNode } from 'react';
import type { Area } from '../service/protocol';
import logoUrl from './logo.png';

type FocusProps = ButtonHTMLAttributes<HTMLButtonElement> & { focusId?: string; autoFocusHere?: boolean; onRemoteFocus?: () => void };

/** Every focusable thing in the launcher is one of these: a real button. */
export function Focusable({ focusId, autoFocusHere, onRemoteFocus, className = '', children, ...rest }: FocusProps) {
  const ref = useRef<HTMLButtonElement>(null);
  const handler = useRef(onRemoteFocus);
  handler.current = onRemoteFocus;
  useEffect(() => {
    const node = ref.current;
    if (!node) return;
    const listener = () => handler.current?.();
    node.addEventListener('remotefocus', listener);
    return () => node.removeEventListener('remotefocus', listener);
  }, []);
  return (
    <button
      ref={ref}
      type="button"
      data-focusable=""
      data-focus-id={focusId}
      {...(autoFocusHere ? { 'data-autofocus': '' } : {})}
      className={'focusable ' + className}
      {...rest}
    >
      {children}
    </button>
  );
}

export function Hints({ back = 'Back' }: { back?: string }) {
  return (
    <footer className="hints" aria-hidden>
      <span><b>◀ ▲ ▼ ▶</b>Move</span>
      <span><b>OK</b>Select</span>
      <span><b>Back</b>{back}</span>
    </footer>
  );
}

export function Logo() {
  return <img className="logo" src={logoUrl} alt="" />;
}

const ICONS: Record<string, ReactNode> = {
  room: <path d="M4 20V9l8-5 8 5v11M9 20v-6h6v6" />,
  colour: <><circle cx="12" cy="12" r="8.5" /><path d="M12 3.5v17M3.5 12h17" /></>,
  response: <path d="M3 16c3 0 3-8 6-8s3 8 6 8 3-8 6-8" />,
  brightness: <><circle cx="12" cy="12" r="4" /><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M5.3 18.7l1.8-1.8M16.9 7.1l1.8-1.8" /></>,
  help: <><circle cx="12" cy="12" r="8.5" /><path d="M9.6 9.4a2.5 2.5 0 1 1 3.6 2.3c-.8.5-1.2 1-1.2 2M12 16.8v.2" /></>,
  play: <path d="M8 5.5v13l11-6.5z" fill="currentColor" stroke="none" />,
  stop: <rect x="6.5" y="6.5" width="11" height="11" rx="2" fill="currentColor" stroke="none" />,
  check: <path d="M5 12.5l4.5 4.5L19 7.5" />,
  chevron: <path d="M9 5l7 7-7 7" />,
};

export function Icon({ name, className }: { name: keyof typeof ICONS | string; className?: string }) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" className={className} aria-hidden>
      {ICONS[name]}
    </svg>
  );
}

/** The lights as you see them from the sofa: the TV in the middle of the wall and each
 *  light, or each zone of a gradient light, where the Hue app placed it. Without
 *  heights it falls back to the room seen from above. */
export function RoomMap({ area, colours = [], small = false, caption }: { area?: Area; colours?: string[]; small?: boolean; caption?: ReactNode }) {
  const layout = area?.layout || [];
  const live = colours.length === layout.length && layout.length > 0;
  const wall = layout.length === 0 || layout.every((p) => p.length === 3);
  return (
    <div className={'room' + (small ? ' small' : '') + (wall ? ' wall' : '')}>
      <div className="room-tv" />
      {!small && <div className="room-label tv">TV</div>}
      {!wall && <div className="room-sofa" />}
      {layout.map(([x, y, z], i) => (
        <div
          key={i}
          className={'light' + (live ? '' : ' idle')}
          style={{ left: `${50 + x * 42}%`, top: `${50 - (wall ? z ?? 0 : y) * 38}%`, ['--c' as string]: live ? colours[i] : '#8f9bc0', ['--delay' as string]: `${(i % 5) * -0.8}s` }}
        >
          <i />
          <b />
        </div>
      ))}
      {caption && <div className="room-caption">{caption}</div>}
    </div>
  );
}

export function Level({ value, of = 5 }: { value: number; of?: number }) {
  return (
    <div className="level" aria-hidden>
      {Array.from({ length: of }, (_, i) => (
        <i key={i} className={i < value ? 'on' : ''} style={{ height: `${40 + i * 15}%` }} />
      ))}
    </div>
  );
}
