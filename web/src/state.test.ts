import { describe, expect, it } from 'vitest';
import type { MachineClient } from './engine/machine-client';
import type { AssembleResult, MachineState } from './engine/protocol';
import { Store, type SourceEditor } from './state';

const reg = { sign: '+' as const, bytes: [0, 0, 0, 0, 0], value: 0 };
function machine(stop: MachineState['stop'], output: MachineState['output'] = {}, time = 0): MachineState {
  return {
    stop, pc: 0, line: 1, a: reg, x: reg, j: reg, i: [reg, reg, reg, reg, reg, reg], overflow: false,
    comparison: 'equal', time, steps: 0, counts: [], output, messages: [],
  };
}
const assembled: AssembleResult = { ok: true, errors: [], warnings: [], lines: [{ line: 1, addresses: [0], executable: true }], start: 0 };

function fakes(runStates: MachineState[] = [machine('halted')]) {
  const calls: string[] = [];
  const client: MachineClient = {
    assemble: async () => (calls.push('assemble'), assembled),
    reset: async () => (calls.push('reset'), machine('none')),
    run: async (_opts, onProgress) => {
      calls.push('run');
      runStates.slice(0, -1).forEach(onProgress);
      return runStates[runStates.length - 1];
    },
    step: async () => (calls.push('step'), machine('budget')),
    stop: () => calls.push('stop'),
    setBreakpoints: async (lines) => (calls.push('breakpoints'), lines),
    supplyInput: async () => void calls.push('input'),
    memory: async () => [],
    deviceDump: async () => [],
  };
  const editor: SourceEditor = {
    getSource: () => ' HLT\n END 0\n', showAssembly: () => {}, showRun: () => {}, breakpoints: () => [], focusFirstError: () => {},
  };
  return { calls, store: new Store(client, editor, { name: 't', inputs: {} }) };
}

describe('the store', () => {
  it('marks the run stale when the text changes after an assembly', async () => {
    const { store } = fakes();
    store.sourceChanged();
    expect(store.state.stale).toBe(false);          // nothing assembled yet: nothing to be stale
    await store.assemble();
    store.sourceChanged();
    expect(store.state.stale).toBe(true);
  });

  it('runs a stale program by assembling, resetting and running, in that order', async () => {
    const { store, calls } = fakes();
    await store.assemble();
    store.sourceChanged();
    calls.length = 0;
    await store.run();
    expect(calls.filter((c) => c !== 'breakpoints')).toEqual(['assemble', 'reset', 'run']);
    expect(store.state.runStatus).toBe('halted');
  });

  it('keeps the output of every progress state and of the final one, per unit', async () => {
    const { store } = fakes([machine('budget', { 18: 'A\n' }), machine('budget', { 18: 'B\n', 19: 'T\n' }), machine('halted', { 18: 'C\n' })]);
    await store.run();
    expect(store.state.output).toEqual({ 18: 'A\nB\nC\n', 19: 'T\n' });
  });

  it('a step that hits nothing leaves the machine paused', async () => {
    const { store } = fakes();
    await store.step();
    expect(store.state.runStatus).toBe('paused');
  });

  it('starts again from the top when Run is pressed after the machine halted', async () => {
    const { store, calls } = fakes();
    await store.run();
    calls.length = 0;
    await store.run();
    expect(calls).toEqual(['reset', 'run']);
  });

  it('after an edit while waiting for input, the line is not given to the old run, and Run starts afresh', async () => {
    const { store, calls } = fakes([machine('waitingForInput')]);
    await store.run();
    expect(store.state.runStatus).toBe('waitingForInput');
    store.sourceChanged();
    calls.length = 0;
    await store.supplyInput('LATE');
    expect(calls).toEqual([]);
    await store.run();
    expect(calls.filter((c) => c !== 'breakpoints')).toEqual(['assemble', 'reset', 'run']);
  });
});
