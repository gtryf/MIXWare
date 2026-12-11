import primes from '../../Examples/primes.mixal?raw';
import { createEditor } from './editor/editor';
import { WorkerMachineClient } from './engine/machine-client';
import { Store } from './state';
import { DevicesPanel } from './ui/devices';
import { MemoryPanel } from './ui/memory';
import { renderMessages } from './ui/messages';
import { renderPrinter } from './ui/printer';
import { RegistersPanel } from './ui/registers';
import { renderStatus } from './ui/status';
import { bindTerminal, renderTerminal } from './ui/terminal';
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

const el = (id: string) => document.getElementById(id)!;
const registers = new RegistersPanel(el('registers'));
const memory = new MemoryPanel(el('memory'), client);
const devices = new DevicesPanel(el('devices'), client);
bindTerminal(el('terminal'), store);

const buttons = bindToolbar(document.querySelector<HTMLElement>('.toolbar')!, store);
bindKeys(document, store);
renderToolbar(buttons, { ...store.state, runStatus: 'running' });   // nothing works until the engine is up

client.whenReady().then(
  () => {
    store.subscribe((s) => {
      renderStatus(status, s);
      renderToolbar(buttons, s);
      renderPrinter(el('printer'), s.output[18] ?? '');
      renderTerminal(el('terminal'), s);
      registers.render(s);
      memory.render(s);
      devices.render(s);
      renderMessages(el('messages'), s);
    });
  },
  (e: unknown) => {
    status.querySelector('[data-status-text]')!.textContent = `The engine did not start: ${e instanceof Error ? e.message : String(e)}`;
  },
);
