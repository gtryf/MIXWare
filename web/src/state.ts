// Everything the page knows apart from the text, which the editor owns. Panels re-render from it.
import type { MachineClient } from './engine/machine-client';
import type { AssembleResult, Inputs, LineCount, MachineState } from './engine/protocol';

export type RunStatus = 'idle' | 'running' | 'paused' | 'waitingForInput' | 'halted' | 'fault' | 'stopped';
export type RunMode = 'run' | 'runToEnd' | 'step';

/** The parts of the editor the store uses; it never keeps a copy of the text. */
export interface SourceEditor {
  getSource(): string;
  showAssembly(result: AssembleResult): void;
  showRun(run: { counts: LineCount[]; line?: number | null } | null): void;
  breakpoints(): number[];
  focusFirstError(): void;
}

export interface Program {
  name: string;
  inputs: Inputs;
}

export interface StoreState {
  program: Program;
  assembled: AssembleResult | null;
  /** The text or the inputs changed after the last assembly. */
  stale: boolean;
  runStatus: RunStatus;
  /** The mode of the last run, so a run that paused for input goes on the same way. */
  lastMode: RunMode;
  machine: MachineState | null;
  /** Everything each unit wrote since the last reset. */
  output: Partial<Record<number, string>>;
  messages: string[];
  breakpoints: number[];
  /** Something went wrong outside the machine (the engine restarted, a request failed). */
  notice: string | null;
  /** How long the last run took in the engine, in milliseconds of wall time. */
  lastRunMs: number | null;
}

const statusOf: Record<MachineState['stop'], RunStatus> = {
  none: 'idle',
  halted: 'halted',
  breakpoint: 'paused',
  budget: 'paused',     // a step that hit nothing
  fault: 'fault',
  waitingForInput: 'waitingForInput',
  stopped: 'stopped',
};

export class Store {
  private listeners = new Set<(s: StoreState) => void>();
  state: StoreState;

  constructor(private readonly client: MachineClient, private readonly editor: SourceEditor, program: Program) {
    this.state = {
      program, assembled: null, stale: false, runStatus: 'idle', lastMode: 'run', machine: null,
      output: {}, messages: [], breakpoints: [], notice: null, lastRunMs: null,
    };
  }

  subscribe(listener: (s: StoreState) => void): () => void {
    this.listeners.add(listener);
    listener(this.state);
    return () => this.listeners.delete(listener);
  }

  private set(patch: Partial<StoreState>): void {
    this.state = { ...this.state, ...patch };
    for (const l of this.listeners) l(this.state);
  }

  get running(): boolean {
    return this.state.runStatus === 'running';
  }

  /** The text or the deck changed: what is on screen no longer belongs to it. */
  sourceChanged(): void {
    if (this.state.assembled && !this.state.stale) this.set({ stale: true });
  }

  /** Another program: nothing on screen belongs to it yet. */
  loadProgram(program: Program): boolean {
    if (this.running) return false;
    this.editor.showRun(null);
    this.set({
      program, assembled: null, stale: false, runStatus: 'idle', machine: null, output: {}, messages: [],
      breakpoints: [], notice: null, lastRunMs: null,
    });
    return true;
  }

  setInputs(inputs: Inputs): void {
    this.set({ program: { ...this.state.program, inputs } });
    this.sourceChanged();
  }

  async breakpointsChanged(lines: number[]): Promise<void> {
    this.set({ breakpoints: lines });
    if (this.state.assembled?.ok && !this.state.stale) await this.guard(() => this.client.setBreakpoints(lines));
  }

  /** Assembles the text; when it assembles, the machine is fresh. Returns whether it did. */
  async assemble(): Promise<boolean> {
    if (this.running) return false;
    const result = await this.guard(() => this.client.assemble(this.editor.getSource(), this.state.program.inputs));
    if (!result) return false;
    this.editor.showAssembly(result);
    this.set({ assembled: result, stale: false, runStatus: 'idle', machine: null, output: {}, messages: [], notice: null });
    if (!result.ok) {
      this.editor.focusFirstError();
      return false;
    }
    const accepted = await this.guard(() => this.client.setBreakpoints(this.editor.breakpoints()));
    if (accepted) this.set({ breakpoints: accepted });
    return this.reset();
  }

  /** A new machine with the program loaded, as if never run. */
  async reset(): Promise<boolean> {
    if (this.running) return false;
    if (!this.state.assembled?.ok || this.state.stale) return this.assemble();
    const state = await this.guard(() => this.client.reset());
    if (!state) return false;
    this.set({ runStatus: 'idle', machine: null, output: {}, messages: [], notice: null });
    this.apply(state);
    return true;
  }

  // Run and Step start from a fresh assembly when the text changed, and from the start again
  // after the machine halted or faulted.
  private async ready(): Promise<boolean> {
    if (!this.state.assembled?.ok || this.state.stale) return this.assemble();
    if (this.state.runStatus === 'halted' || this.state.runStatus === 'fault') return this.reset();
    return true;
  }

  async run(mode: Exclude<RunMode, 'step'> = 'run'): Promise<void> {
    if (this.running || !(await this.ready())) return;
    this.set({ runStatus: 'running', lastMode: mode, notice: null });
    const t0 = performance.now();
    const state = await this.guard(() =>
      this.client.run({ stopAtBreakpoints: mode === 'run' }, (progress) => this.apply(progress, 'running')),
    );
    if (!state) {
      this.set({ runStatus: 'idle' });
      return;
    }
    this.set({ lastRunMs: performance.now() - t0 });
    this.apply(state);
  }

  async step(): Promise<void> {
    if (this.running || !(await this.ready())) return;
    this.set({ lastMode: 'step' });
    const state = await this.guard(() => this.client.step());
    if (state) this.apply(state);
  }

  stop(): void {
    if (this.running) this.client.stop();
  }

  /** Gives the terminal its line and goes on in the mode the run was in. */
  async supplyInput(line: string): Promise<void> {
    if (this.state.runStatus !== 'waitingForInput' || this.state.stale) return;
    await this.guard(() => this.client.supplyInput(line));
    if (this.state.lastMode === 'step') await this.step();
    else await this.run(this.state.lastMode);
  }

  /** A state from the engine: the output it carries is added to what came before. */
  private apply(state: MachineState, status?: RunStatus): void {
    const output = { ...this.state.output };
    for (const [unit, text] of Object.entries(state.output)) {
      const u = Number(unit);
      output[u] = (output[u] ?? '') + (text ?? '');
    }
    this.editor.showRun({ counts: state.counts, line: state.line ?? null });
    this.set({
      machine: state,
      output,
      messages: [...this.state.messages, ...state.messages],
      runStatus: status ?? statusOf[state.stop],
    });
  }

  private async guard<T>(call: () => Promise<T>): Promise<T | null> {
    try {
      return await call();
    } catch (e) {
      this.set({ notice: e instanceof Error ? e.message : String(e) });
      return null;
    }
  }

  /** The engine was replaced after it stopped answering; nothing it held is left. */
  machineRestarted(message: string): void {
    this.editor.showRun(null);
    this.set({ runStatus: 'idle', machine: null, assembled: null, notice: message });
  }
}
