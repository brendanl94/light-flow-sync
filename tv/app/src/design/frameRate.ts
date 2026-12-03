import { useSyncExternalStore } from 'react';

// One frame counter for the whole launcher: the Diagnostics screen shows it and the
// development report sends it. It only runs while something is subscribed.

export interface FrameRate {
  fps: number;
  worstMs: number;
}

let current: FrameRate = { fps: 0, worstMs: 0 };
const listeners = new Set<() => void>();
let raf = 0;

function run() {
  let frames = 0;
  let worst = 0;
  let last = performance.now();
  let windowStart = last;
  const tick = (now: number) => {
    frames += 1;
    worst = Math.max(worst, now - last);
    last = now;
    if (now - windowStart >= 1000) {
      current = { fps: Math.round((frames * 1000) / (now - windowStart)), worstMs: Math.round(worst) };
      frames = 0;
      worst = 0;
      windowStart = now;
      listeners.forEach((listener) => listener());
    }
    raf = requestAnimationFrame(tick);
  };
  raf = requestAnimationFrame(tick);
}

export function subscribeFrameRate(listener: () => void) {
  listeners.add(listener);
  if (listeners.size === 1) run();
  return () => {
    listeners.delete(listener);
    if (listeners.size === 0) cancelAnimationFrame(raf);
  };
}

export const frameRate = () => current;

export function useFrameRate(): FrameRate {
  return useSyncExternalStore(subscribeFrameRate, frameRate);
}
