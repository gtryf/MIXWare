import { describe, expect, it } from 'vitest';
import machine from '../../../src/MIXLib/Machine.cs?raw';
import { ALL_OPS } from './reference';

// The engine's own table: name, default field, C and time of every operation it knows.
const engine = [...machine.matchAll(/Name = "(\w+)", DefaultField = (\d+), OpCode = (\d+), Time = (\d+)/g)]
  .map(([, name, f, c, time]) => ({ name, c: Number(c), f: Number(f), time: Number(time) }));

describe('the instruction chart', () => {
  it('reads the engine table', () => {
    expect(engine.length).toBeGreaterThan(100);
  });

  it('has every operation of the engine, with its C, F and time, and nothing else', () => {
    const chart = ALL_OPS.map(({ name, c, f, time }) => ({ name, c, f, time }));
    const byName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name);
    expect([...chart].sort(byName)).toEqual([...engine].sort(byName));
  });
});
