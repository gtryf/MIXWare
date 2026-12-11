import { EditorState } from '@codemirror/state';
import { lineNumbers } from '@codemirror/view';
import { describe, expect, it } from 'vitest';
import { assemblyField, breakpointLines, programGutters, setAssembly, setCounts, setCurrentLine, toggleBreakpoint, currentLineField, countField } from './gutters';

function program(doc: string, executable: number[]) {
  let state = EditorState.create({ doc, extensions: programGutters(lineNumbers()) });
  state = state.update({ effects: setAssembly.of(executable) }).state;
  return state;
}

const source = '* c\nX EQU 5\n NOP\n HLT\n END 0\n';

describe('breakpoints', () => {
  it('can be set only on a line that holds an instruction', () => {
    let state = program(source, [3, 4]);
    state = state.update({ effects: toggleBreakpoint.of(state.doc.line(2).from) }).state;   // EQU
    expect(breakpointLines(state)).toEqual([]);
    state = state.update({ effects: toggleBreakpoint.of(state.doc.line(3).from + 2) }).state;
    expect(breakpointLines(state)).toEqual([3]);
    state = state.update({ effects: toggleBreakpoint.of(state.doc.line(3).from) }).state;
    expect(breakpointLines(state)).toEqual([]);
  });

  it('move with their line when a line is inserted above them', () => {
    let state = program(source, [3, 4]);
    state = state.update({ effects: toggleBreakpoint.of(state.doc.line(4).from) }).state;
    state = state.update({ changes: { from: 0, insert: '* new\n' } }).state;
    expect(breakpointLines(state)).toEqual([5]);
  });
});

describe('after an edit', () => {
  it('the run is stale, the current line is gone and the counts stay on their own lines', () => {
    let state = program(source, [3, 4]);
    state = state.update({ effects: [setCounts.of([{ line: 4, count: 1, units: 1 }]), setCurrentLine.of(4)] }).state;
    expect(state.field(currentLineField)).toBe(state.doc.line(4).from);
    state = state.update({ changes: { from: 0, insert: '* new\n' } }).state;
    expect(state.field(assemblyField).stale).toBe(true);
    expect(state.field(currentLineField)).toBeNull();
    const at: number[] = [];
    state.field(countField).between(0, state.doc.length, (from) => {
      at.push(state.doc.lineAt(from).number);
    });
    expect(at).toEqual([5]);
  });

  it('a new assembly is not stale', () => {
    let state = program(source, [3, 4]);
    state = state.update({ changes: { from: 0, insert: ' ' } }).state;
    state = state.update({ effects: setAssembly.of([3, 4]) }).state;
    expect(state.field(assemblyField).stale).toBe(false);
  });
});
