import type { Store, StoreState } from '../state';

export interface ToolbarButtons {
  assemble: HTMLButtonElement;
  run: HTMLButtonElement;
  runToEnd: HTMLButtonElement;
  step: HTMLButtonElement;
  stop: HTMLButtonElement;
  reset: HTMLButtonElement;
}

export function bindToolbar(root: HTMLElement, store: Store): ToolbarButtons {
  const button = (name: string) => root.querySelector<HTMLButtonElement>(`[data-action="${name}"]`)!;
  const b: ToolbarButtons = {
    assemble: button('assemble'), run: button('run'), runToEnd: button('run-to-end'),
    step: button('step'), stop: button('stop'), reset: button('reset'),
  };
  b.assemble.addEventListener('click', () => void store.assemble());
  b.run.addEventListener('click', () => void store.run('run'));
  b.runToEnd.addEventListener('click', () => void store.run('runToEnd'));
  b.step.addEventListener('click', () => void store.step());
  b.stop.addEventListener('click', () => store.stop());
  b.reset.addEventListener('click', () => void store.reset());
  return b;
}

/** A button is enabled only when pressing it does something. */
export function renderToolbar(b: ToolbarButtons, s: StoreState): void {
  const running = s.runStatus === 'running';
  // While the machine waits for a line, Run and Step would only wait again; once the text changed they start afresh.
  const waiting = s.runStatus === 'waitingForInput' && !s.stale;
  b.stop.disabled = !running;
  b.assemble.disabled = running;
  b.reset.disabled = running;
  b.run.disabled = running || waiting;
  b.runToEnd.disabled = running || waiting;
  b.step.disabled = running || waiting;
}

/** Ctrl+Enter Run · Ctrl+Shift+Enter Step · Escape Stop (outside dialogs). */
export function bindKeys(target: Document, store: Store): void {
  target.addEventListener('keydown', (e) => {
    const mod = e.ctrlKey || e.metaKey;
    if (mod && e.key === 'Enter') {
      e.preventDefault();
      void (e.shiftKey ? store.step() : store.run('run'));
    } else if (e.key === 'Escape' && store.running && !(e.target as Element | null)?.closest?.('dialog')) {
      e.preventDefault();
      store.stop();
    }
  });
}
