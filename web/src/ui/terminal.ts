import type { Store, StoreState } from '../state';

/** The typewriter terminal reads 14 words of 5 characters: one line of at most 70. */
export const TERMINAL_COLUMNS = 70;

export const clampTerminalLine = (text: string) => text.slice(0, TERMINAL_COLUMNS);

export function bindTerminal(root: HTMLElement, store: Store): void {
  const form = root.querySelector<HTMLFormElement>('[data-terminal-form]')!;
  const input = form.querySelector<HTMLInputElement>('input')!;
  input.maxLength = TERMINAL_COLUMNS;
  form.addEventListener('submit', (e) => {
    e.preventDefault();
    const line = clampTerminalLine(input.value);
    input.value = '';
    void store.supplyInput(line);
  });
}

export function renderTerminal(root: HTMLElement, s: StoreState): void {
  root.querySelector<HTMLElement>('[data-terminal-output]')!.textContent = (s.output[19] ?? '').replace(/\r\n/g, '\n');
  const form = root.querySelector<HTMLFormElement>('[data-terminal-form]')!;
  const waiting = s.runStatus === 'waitingForInput' && !s.stale;   // after an edit, the line would go to a run that is gone
  const wasHidden = form.hidden;
  form.hidden = !waiting;
  if (waiting && wasHidden) form.querySelector('input')!.focus();
}
