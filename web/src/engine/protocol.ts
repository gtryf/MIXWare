// The session's messages, as src/MIXSession/Messages.cs defines them (camelCase JSON).

export type Inputs = Partial<Record<number, string>>;

export interface Request {
  id: number;
  op: 'assemble' | 'reset' | 'run' | 'step' | 'stop' | 'state' | 'breakpoints' | 'input' | 'memory' | 'deviceDump';
  source?: string;
  inputs?: Inputs;
  maxSteps?: number;
  stopAtBreakpoints?: boolean;
  lines?: number[];
  from?: number;
  count?: number;
  text?: string;
  unit?: number;
}

export interface Response {
  id: number;
  ok: boolean;
  error?: string;
  assembly?: AssembleResult;
  state?: MachineState;
  breakpoints?: number[];
  memory?: MemoryRow[];
}

export interface AssembleResult {
  ok: boolean;
  errors: Diagnostic[];
  warnings: Diagnostic[];
  lines: LineInfo[];
  start?: number;
}

/** Line and column are 1-based; column 0 means the whole line. */
export interface Diagnostic {
  line: number;
  column: number;
  text: string;
}

export interface LineInfo {
  line: number;
  addresses: number[];
  executable: boolean;
}

export type Stop = 'none' | 'halted' | 'breakpoint' | 'budget' | 'fault' | 'waitingForInput' | 'stopped';

export interface MachineState {
  stop: Stop;
  stopMessage?: string;
  pc: number;
  line?: number;
  a: Reg;
  x: Reg;
  j: Reg;
  i: Reg[];
  overflow: boolean;
  comparison: 'less' | 'equal' | 'greater';
  time: number;
  steps: number;
  counts: LineCount[];
  /** Text each unit wrote since the previous state. */
  output: Partial<Record<number, string>>;
  messages: string[];
}

export interface Reg {
  sign: '+' | '-';
  bytes: number[];
  value: number;
}

export interface LineCount {
  line: number;
  count: number;
  units: number;
}

export interface MemoryRow {
  location: number;
  sign: '+' | '-';
  bytes: number[];
  value: number;
  disassembly: string;
}

/** Messages between the page and the engine worker. */
export type ToWorker =
  | { kind: 'request'; request: Request }
  | { kind: 'run'; id: number; stopAtBreakpoints: boolean }
  | { kind: 'stop' };

export type FromWorker =
  | { kind: 'ready' }
  | { kind: 'failed'; error: string }
  | { kind: 'response'; response: Response }
  | { kind: 'progress'; id: number; state: MachineState };
