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
import { createDeck } from './ui/deck';
import { bindHelp } from './help/help';
import { bindHints } from './ui/hints';
import { deckInputs, Programs } from './ui/programs';
import '@fontsource/ibm-plex-sans/latin-400.css';
import '@fontsource/ibm-plex-sans/latin-500.css';
import '@fontsource/ibm-plex-sans/latin-600.css';
import '@fontsource/ibm-plex-mono/latin-400.css';
import '@fontsource/ibm-plex-mono/latin-600.css';
import '@fontsource/rye/latin-400.css';
import './styles.css';

const status = document.querySelector<HTMLElement>('#status')!;
const announce = document.querySelector<HTMLElement>('#announce')!;

let store: Store;
let programs: Programs;
let breakpoints: number[] = [];

const client = new WorkerMachineClient((message) => store.machineRestarted(message));
const editor = createEditor(document.querySelector<HTMLElement>('#editor')!, '', {
  onChange: () => {
    store.sourceChanged();
    programs.edited();
  },
  onBreakpointsChange: (lines) => {
    const added = lines.find((l) => !breakpoints.includes(l));
    const removed = breakpoints.find((l) => !lines.includes(l));
    announce.textContent = added ? `Breakpoint set on line ${added}.` : removed ? `Breakpoint removed from line ${removed}.` : '';
    breakpoints = lines;
    void store.breakpointsChanged(lines);
  },
});
store = new Store(client, editor, { name: '', inputs: {} });
const deck = createDeck(document.querySelector<HTMLElement>('#deck')!, (text) => {
  store.setInputs(text ? { 16: text } : {});
  editor.markStale();
  programs.edited();
});
programs = new Programs(document.querySelector<HTMLElement>('#programs')!, {
  getSource: () => editor.getSource(),
  getDeck: () => deck.getText(),
  running: () => store.running,
  show(program) {
    editor.load(program.source);
    deck.setText(program.inputs['16'] ?? '');
    breakpoints = [];
    store.loadProgram({ name: program.name, inputs: deckInputs(program) });
  },
});
const opened = programs.start();

const el = (id: string) => document.getElementById(id)!;
const registers = new RegistersPanel(el('registers'));
const memory = new MemoryPanel(el('memory'), client);
const devices = new DevicesPanel(el('devices'), client);
bindTerminal(el('terminal'), store);

const buttons = bindToolbar(document.querySelector<HTMLElement>('.toolbar')!, store);
bindKeys(document, store);
bindHints();
bindHelp(document.querySelector<HTMLDialogElement>('#help')!, document.querySelector<HTMLButtonElement>('[data-help-open]')!);
renderToolbar(buttons, { ...store.state, runStatus: 'running' });   // nothing works until the engine is up

Promise.all([client.whenReady(), opened]).then(
  () => {
    store.subscribe((s) => {
      programs.render();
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
