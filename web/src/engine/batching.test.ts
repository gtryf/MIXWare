import { describe, expect, it } from 'vitest';
import { MAX_BATCH, MIN_BATCH, mergeStates, nextBatch } from './batching';
import type { MachineState } from './protocol';

const reg = { sign: '+' as const, bytes: [0, 0, 0, 0, 0], value: 0 };
function state(time: number, output: Partial<Record<number, string>>, messages: string[] = []): MachineState {
  return {
    stop: 'budget', pc: 0, a: reg, x: reg, j: reg, i: [reg, reg, reg, reg, reg, reg], overflow: false,
    comparison: 'equal', time, steps: time, counts: [], output, messages,
  };
}

describe('nextBatch', () => {
  it('doubles a quick batch and halves a slow one, within bounds', () => {
    expect(nextBatch(500, 2)).toBe(1000);
    expect(nextBatch(500, 60)).toBe(250);
    expect(nextBatch(500, 20)).toBe(500);
    expect(nextBatch(MAX_BATCH, 1)).toBe(MAX_BATCH);
    expect(nextBatch(MIN_BATCH, 100)).toBe(MIN_BATCH);
  });
});

describe('mergeStates', () => {
  it('keeps the output of every state in order and the rest from the later one', () => {
    const merged = mergeStates(state(10, { 18: 'A\n' }, ['one']), state(20, { 18: 'B\n', 19: 'T\n' }, ['two']));
    expect(merged.output).toEqual({ 18: 'A\nB\n', 19: 'T\n' });
    expect(merged.messages).toEqual(['one', 'two']);
    expect(merged.time).toBe(20);
  });

  it('returns the later state when there is nothing before it', () => {
    const later = state(5, { 18: 'X' });
    expect(mergeStates(undefined, later)).toBe(later);
  });
});
