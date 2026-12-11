import type { StoreState } from '../state';

export const TIME_NOTE = 'Instruction units only; idle time on I/O and HLT is not counted (TAOCP p.138).';

const at = (line: number | null | undefined) => (line ? `line ${line}` : 'a word with no source line');

/** The status line in words. */
export function statusText(s: StoreState): string {
  if (s.notice) return s.notice;
  const a = s.assembled;
  if (a && !a.ok) {
    const first = a.errors[0];
    const count = `${a.errors.length} error${a.errors.length === 1 ? '' : 's'}`;
    return first ? `Assembly failed: ${count}. Line ${first.line}: ${first.text}` : `Assembly failed: ${count}.`;
  }
  if (s.stale) return 'Source changed — Run or Step will assemble again.';
  const m = s.machine;
  switch (s.runStatus) {
    case 'running':
      return 'Running…';
    case 'halted':
      return 'Halted.';
    case 'paused':
      return m?.stop === 'breakpoint' ? `Stopped at breakpoint, ${at(m.line)}.` : `Paused at ${at(m?.line)}.`;
    case 'fault':
      return `Fault at ${at(m?.line)}: ${m?.stopMessage ?? 'the machine stopped'}.`;
    case 'waitingForInput':
      return 'Waiting for terminal input.';
    case 'stopped':
      return `Stopped at ${at(m?.line)}.`;
    case 'idle':
      return a ? 'Assembled. Ready to run.' : 'Ready.';
  }
}

export function timeText(s: StoreState): string | null {
  return s.machine && !s.stale ? `time: ${s.machine.time.toLocaleString('en-US')} u` : null;
}

export function renderStatus(root: HTMLElement, s: StoreState): void {
  root.querySelector<HTMLElement>('[data-status-text]')!.textContent = statusText(s);
  const time = root.querySelector<HTMLElement>('[data-status-time]')!;
  const value = timeText(s);
  time.hidden = value === null;
  time.querySelector<HTMLElement>('[data-time-value]')!.textContent = value ?? '';
  root.dataset.runStatus = s.runStatus;
  if (s.lastRunMs !== null) root.dataset.runMs = s.lastRunMs.toFixed(1);
}
