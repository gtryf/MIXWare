import primes from '../../Examples/primes.mixal?raw';
import { createEditor } from './editor/editor';
import { WorkerMachineClient } from './engine/machine-client';
import { Store } from './state';
import { renderStatus } from './ui/status';
import { bindKeys, bindToolbar, renderToolbar } from './ui/toolbar';
import './styles.css';

const status = document.querySelector<HTMLElement>('#status')!;
const announce = document.querySelector<HTMLElement>('#announce')!;

let store: Store;
let breakpoints: number[] = [];

const client = new WorkerMachineClient((message) => store.machineRestarted(message));
const editor = createEditor(document.querySelector<HTMLElement>('#editor')!, primes, {
  onChange: () => store.sourceChanged(),
  onBreakpointsChange: (lines) => {
    const added = lines.find((l) => !breakpoints.includes(l));
    const removed = breakpoints.find((l) => !lines.includes(l));
    announce.textContent = added ? `Breakpoint set on line ${added}.` : removed ? `Breakpoint removed from line ${removed}.` : '';
    breakpoints = lines;
    void store.breakpointsChanged(lines);
  },
});
store = new Store(client, editor, { name: 'primes', inputs: {} });

const buttons = bindToolbar(document.querySelector<HTMLElement>('.toolbar')!, store);
bindKeys(document, store);
renderToolbar(buttons, { ...store.state, runStatus: 'running' });   // nothing works until the engine is up

client.whenReady().then(
  () => {
    store.subscribe((s) => {
      renderStatus(status, s);
      renderToolbar(buttons, s);
    });
  },
  (e: unknown) => {
    status.querySelector('[data-status-text]')!.textContent = `The engine did not start: ${e instanceof Error ? e.message : String(e)}`;
  },
);
