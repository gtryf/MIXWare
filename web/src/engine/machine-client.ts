import type {
  AssembleResult, FromWorker, Inputs, MachineState, MemoryRow, Request, Response, ToWorker,
} from './protocol';

/**
 * The page's only way to the machine. Every call is a message, so the engine can live in a
 * worker today and behind a WebSocket later without the page changing.
 */
export interface MachineClient {
  assemble(source: string, inputs: Inputs): Promise<AssembleResult>;
  reset(): Promise<MachineState>;
  run(opts: { stopAtBreakpoints: boolean }, onProgress: (s: MachineState) => void): Promise<MachineState>;
  step(): Promise<MachineState>;
  /** Fire and forget; a run in progress resolves with stop: "stopped". */
  stop(): void;
  setBreakpoints(lines: number[]): Promise<number[]>;
  supplyInput(line: string): Promise<void>;
  memory(from: number, count: number): Promise<MemoryRow[]>;
  /** The words a tape or disk holds, in order. */
  deviceDump(unit: number): Promise<MemoryRow[]>;
}

export class MachineRestartedError extends Error {
  constructor() {
    super('The machine was restarted; its state was lost.');
  }
}

/** How long a running worker may stay silent after Stop before it is replaced. */
export const WATCHDOG_MS = 2000;

interface Pending {
  resolve: (r: Response) => void;
  reject: (e: Error) => void;
  onProgress?: (s: MachineState) => void;
}

function createWorker(): Worker {
  return new Worker(new URL('./engine.worker.ts', import.meta.url), { type: 'module' });
}

export class WorkerMachineClient implements MachineClient {
  private worker!: Worker;
  private ready!: Promise<void>;
  private nextId = 1;
  private readonly pending = new Map<number, Pending>();
  private runId: number | undefined;
  private lastHeard = 0;

  /** onRestart: told when a hung worker was replaced and the machine's state lost. */
  constructor(
    private readonly onRestart: (message: string) => void = () => {},
    private readonly makeWorker: () => Worker = createWorker,
  ) {
    this.startWorker();
  }

  /** Resolves when the engine has started; rejects when it cannot start. */
  whenReady(): Promise<void> {
    return this.ready;
  }

  private startWorker(): void {
    this.worker = this.makeWorker();
    this.ready = new Promise<void>((resolve, reject) => {
      this.worker.onmessage = (event: MessageEvent<FromWorker>) => {
        this.lastHeard = performance.now();
        const message = event.data;
        switch (message.kind) {
          case 'ready':
            resolve();
            break;
          case 'failed':
            reject(new Error(message.error));
            break;
          case 'progress':
            this.pending.get(message.id)?.onProgress?.(message.state);
            break;
          case 'response': {
            const id = message.response.id;
            const waiting = this.pending.get(id);
            this.pending.delete(id);
            if (id === this.runId) this.runId = undefined;
            waiting?.resolve(message.response);
            break;
          }
        }
      };
      this.worker.onerror = (event) => reject(new Error(event.message || 'The engine could not start.'));
    });
  }

  private send(message: ToWorker, id: number, onProgress?: (s: MachineState) => void): Promise<Response> {
    return new Promise<Response>((resolve, reject) => {
      this.pending.set(id, { resolve, reject, onProgress });
      this.worker.postMessage(message);
    });
  }

  private async request(request: Omit<Request, 'id'>): Promise<Response> {
    const id = this.nextId++;
    const response = await this.send({ kind: 'request', request: { ...request, id } }, id);
    if (!response.ok) throw new Error(response.error);
    return response;
  }

  private static state(response: Response): MachineState {
    if (!response.state) throw new Error('The engine sent no machine state.');
    return response.state;
  }

  async assemble(source: string, inputs: Inputs): Promise<AssembleResult> {
    const response = await this.request({ op: 'assemble', source, inputs });
    if (!response.assembly) throw new Error('The engine sent no assembly.');
    return response.assembly;
  }

  async reset(): Promise<MachineState> {
    return WorkerMachineClient.state(await this.request({ op: 'reset' }));
  }

  async run(opts: { stopAtBreakpoints: boolean }, onProgress: (s: MachineState) => void): Promise<MachineState> {
    const id = this.nextId++;
    this.runId = id;
    const response = await this.send({ kind: 'run', id, stopAtBreakpoints: opts.stopAtBreakpoints }, id, onProgress);
    if (!response.ok) throw new Error(response.error);
    return WorkerMachineClient.state(response);
  }

  async step(): Promise<MachineState> {
    return WorkerMachineClient.state(await this.request({ op: 'step' }));
  }

  stop(): void {
    if (this.runId === undefined) return;
    const stoppedAt = performance.now();
    this.worker.postMessage({ kind: 'stop' } satisfies ToWorker);
    setTimeout(() => {
      if (this.runId !== undefined && this.lastHeard < stoppedAt) this.restart();
    }, WATCHDOG_MS);
  }

  // A worker that does not answer Stop is replaced; whatever it held is lost, and the user is told.
  private restart(): void {
    this.worker.terminate();
    const error = new MachineRestartedError();
    for (const waiting of this.pending.values()) waiting.reject(error);
    this.pending.clear();
    this.runId = undefined;
    this.startWorker();
    this.onRestart(error.message);
  }

  async setBreakpoints(lines: number[]): Promise<number[]> {
    return (await this.request({ op: 'breakpoints', lines })).breakpoints ?? [];
  }

  async supplyInput(line: string): Promise<void> {
    await this.request({ op: 'input', text: line });
  }

  async memory(from: number, count: number): Promise<MemoryRow[]> {
    return (await this.request({ op: 'memory', from, count })).memory ?? [];
  }

  async deviceDump(unit: number): Promise<MemoryRow[]> {
    return (await this.request({ op: 'deviceDump', unit })).memory ?? [];
  }
}
