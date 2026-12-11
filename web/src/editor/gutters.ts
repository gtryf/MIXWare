// What the editor knows about the program beside its text: which lines hold instructions,
// the breakpoints, each line's count and units, and the line PC is on. All of it is kept
// at positions in the document, so it moves with the text when lines are inserted above.
import { EditorState, RangeSet, RangeSetBuilder, StateEffect, StateField, type Extension, type Text } from '@codemirror/state';
import { Decoration, EditorView, GutterMarker, gutter, type DecorationSet } from '@codemirror/view';
import type { LineCount } from '../engine/protocol';

class Mark extends GutterMarker {}
const mark = new Mark();

class Count extends GutterMarker {
  constructor(readonly count: number, readonly units: number, readonly locations: number[] = []) {
    super();
  }
  override eq(other: Count): boolean {
    return other.count === this.count && other.units === this.units && other.locations.join() === this.locations.join();
  }
}

function lineStarts<T extends GutterMarker>(doc: Text, lines: Iterable<[number, T]>): RangeSet<T> {
  const builder = new RangeSetBuilder<T>();
  const sorted = [...lines].filter(([l]) => l >= 1 && l <= doc.lines).sort((a, b) => a[0] - b[0]);
  let previous = 0;
  for (const [line, value] of sorted) {
    if (line === previous) continue;
    builder.add(doc.line(line).from, doc.line(line).from, value);
    previous = line;
  }
  return builder.finish();
}

function linesOf(doc: Text, set: RangeSet<GutterMarker>): number[] {
  const lines = new Set<number>();
  set.between(0, doc.length, (from) => {
    lines.add(doc.lineAt(from).number);
  });
  return [...lines].sort((a, b) => a - b);
}

function hasAt(set: RangeSet<GutterMarker>, from: number): boolean {
  let found = false;
  set.between(from, from, () => {
    found = true;
    return false;
  });
  return found;
}

// ---- Effects --------------------------------------------------------------------------

/** A fresh assembly: its executable lines; the run is no longer stale. */
export const setAssembly = StateEffect.define<number[]>();
/** Counts and units per line from the last machine state, with the locations each line assembled to; null clears them. */
export const setCounts = StateEffect.define<(LineCount & { locations?: number[] })[] | null>();
/** The source line of PC, or null when it has none. */
export const setCurrentLine = StateEffect.define<number | null>();
export const setBreakpoints = StateEffect.define<number[]>();
/** Something the run depends on changed outside the text (the card deck): what is shown no longer belongs to it. */
export const markStale = StateEffect.define<null>();
/** Toggles the breakpoint on the line holding this position, if that line holds an instruction. */
export const toggleBreakpoint = StateEffect.define<number>();

// ---- Fields ---------------------------------------------------------------------------

interface Assembly {
  executable: RangeSet<Mark>;
  /** True once the text changed after the last assembly: what is shown no longer belongs to it. */
  stale: boolean;
  assembled: boolean;
}

export const assemblyField = StateField.define<Assembly>({
  create: () => ({ executable: RangeSet.empty, stale: false, assembled: false }),
  update(value, tr) {
    let next = value;
    if (tr.docChanged) next = { ...next, executable: next.executable.map(tr.changes), stale: next.assembled };
    for (const e of tr.effects) {
      if (e.is(setAssembly)) {
        next = { executable: lineStarts(tr.state.doc, e.value.map((l) => [l, mark] as [number, Mark])), stale: false, assembled: true };
      }
      if (e.is(markStale) && next.assembled) next = { ...next, stale: true };
    }
    return next;
  },
});

export const breakpointField = StateField.define<RangeSet<Mark>>({
  create: () => RangeSet.empty,
  update(value, tr) {
    let next = tr.docChanged ? value.map(tr.changes) : value;
    for (const e of tr.effects) {
      if (e.is(setBreakpoints)) {
        next = lineStarts(tr.state.doc, e.value.map((l) => [l, mark] as [number, Mark]));
      } else if (e.is(toggleBreakpoint)) {
        const line = tr.state.doc.lineAt(e.value);
        if (!hasAt(tr.state.field(assemblyField).executable, line.from)) continue;
        next = hasAt(next, line.from)
          ? next.update({ filter: (from) => from !== line.from })
          : next.update({ add: [mark.range(line.from)] });
      }
    }
    return next;
  },
});

export const countField = StateField.define<RangeSet<Count>>({
  create: () => RangeSet.empty,
  update(value, tr) {
    let next = tr.docChanged ? value.map(tr.changes) : value;
    for (const e of tr.effects) {
      if (e.is(setCounts)) {
        next = e.value ? lineStarts(tr.state.doc, e.value.map((c) => [c.line, new Count(c.count, c.units, c.locations)] as [number, Count])) : RangeSet.empty;
      }
    }
    return next;
  },
});

/** The start of PC's line, or null. Any edit clears it: the run no longer matches the text. */
export const currentLineField = StateField.define<number | null>({
  create: () => null,
  update(value, tr) {
    let next = tr.docChanged ? null : value;
    for (const e of tr.effects) {
      if (e.is(setCurrentLine)) next = e.value && e.value <= tr.state.doc.lines ? tr.state.doc.line(e.value).from : null;
      if (e.is(setAssembly) || e.is(markStale)) next = null;
    }
    return next;
  },
  provide: (field) =>
    EditorView.decorations.from(field, (from): DecorationSet =>
      from === null ? Decoration.none : Decoration.set([Decoration.line({ class: 'cm-pc-line' }).range(from)]),
    ),
});

export function breakpointLines(state: EditorState): number[] {
  return linesOf(state.doc, state.field(breakpointField));
}

export function executableLines(state: EditorState): number[] {
  return linesOf(state.doc, state.field(assemblyField).executable);
}

// ---- Gutters --------------------------------------------------------------------------

class BreakpointMarker extends GutterMarker {
  constructor(readonly line: number, readonly executable: boolean, readonly set: boolean, readonly current: boolean) {
    super();
  }
  override eq(o: BreakpointMarker): boolean {
    return o.line === this.line && o.executable === this.executable && o.set === this.set && o.current === this.current;
  }
  override toDOM(): Node {
    const box = document.createElement('span');
    box.className = 'cm-bp-cell';
    if (this.executable) {
      const button = document.createElement('button');
      button.type = 'button';
      button.tabIndex = -1;   // Ctrl+B toggles from the keyboard; a stop per line would flood Tab
      button.className = 'cm-bp' + (this.set ? ' cm-bp-set' : '');
      button.setAttribute('aria-label', `Breakpoint on line ${this.line}`);
      button.setAttribute('aria-pressed', String(this.set));
      button.dataset.help = this.set
        ? 'Remove the breakpoint. Ctrl+B on the line does the same.'
        : 'Set a breakpoint: Run stops before this line runs. Ctrl+B on the line does the same.';
      box.append(button);
    }
    if (this.current) {
      const pc = document.createElement('span');
      pc.className = 'cm-pc-marker';
      pc.textContent = '▶';
      pc.setAttribute('aria-label', 'Current line');
      box.append(pc);
    }
    return box;
  }
}

// Sizes the breakpoint gutter without a control of its own (the cell has a fixed minimum width).
class SpacerMarker extends GutterMarker {
  override toDOM(): Node {
    const box = document.createElement('span');
    box.className = 'cm-bp-cell';
    return box;
  }
}

class CountMarker extends GutterMarker {
  constructor(readonly count: number, readonly units: number, readonly stale: boolean, readonly locations: number[]) {
    super();
  }
  override eq(o: CountMarker): boolean {
    return o.count === this.count && o.units === this.units && o.stale === this.stale && o.locations.join() === this.locations.join();
  }
  override toDOM(): Node {
    const cell = document.createElement('span');
    cell.className = 'cm-count' + (this.stale ? ' cm-count-stale' : '');
    cell.textContent = formatCount(this.count, this.units);
    const where = this.locations.length ? `Location ${this.locations.map((l) => String(l).padStart(4, '0')).join(', ')}: ` : '';
    if (this.locations.length) cell.dataset.locations = this.locations.join(' ');
    cell.dataset.help = this.stale
      ? 'Out of date: the source changed after this run.'
      : `${where}executed ${this.count.toLocaleString('en-US')} times, ${this.units.toLocaleString('en-US')} u in all`;
    return cell;
  }
}

export function formatCount(count: number, units: number): string {
  return `${count.toLocaleString('en-US')} · ${units.toLocaleString('en-US')}u`;
}

const changedFields = (update: { startState: EditorState; state: EditorState }) =>
  [assemblyField, breakpointField, countField, currentLineField].some(
    (f) => update.startState.field(f as StateField<unknown>) !== update.state.field(f as StateField<unknown>),
  );

const breakpointGutter = gutter({
  class: 'cm-breakpoint-gutter',
  lineMarker(view, line) {
    const state = view.state;
    const executable = hasAt(state.field(assemblyField).executable, line.from);
    const current = state.field(currentLineField) === line.from;
    if (!executable && !current) return null;
    const number = state.doc.lineAt(line.from).number;
    return new BreakpointMarker(number, executable, hasAt(state.field(breakpointField), line.from), current);
  },
  lineMarkerChange: changedFields,
  initialSpacer: () => new SpacerMarker(),
  domEventHandlers: {
    mousedown(view, line) {
      view.dispatch({ effects: toggleBreakpoint.of(line.from) });
      return true;
    },
  },
});

const countGutter = gutter({
  class: 'cm-count-gutter',
  lineMarker(view, line) {
    let found: Count | null = null;
    view.state.field(countField).between(line.from, line.from, (_f, _t, value) => {
      found = value;
      return false;
    });
    const c = found as Count | null;
    return c ? new CountMarker(c.count, c.units, view.state.field(assemblyField).stale, c.locations) : null;
  },
  lineMarkerChange: changedFields,
});

const theme = EditorView.baseTheme({
  '.cm-breakpoint-gutter .cm-gutterElement': { padding: '0 2px', cursor: 'default' },
  '.cm-bp-cell': { display: 'inline-flex', alignItems: 'center', gap: '1px', minWidth: '2.2em' },
  '.cm-bp': {
    width: '0.8em', height: '0.8em', padding: 0, border: '1px solid transparent', borderRadius: '50%',
    background: 'transparent', cursor: 'pointer',
  },
  '.cm-gutterElement:hover .cm-bp': { borderColor: 'var(--bp, #c0392b)' },
  '.cm-bp.cm-bp-set': { background: 'var(--bp, #c0392b)', borderColor: 'var(--bp, #c0392b)', boxShadow: '0 0 0 2px var(--surface, transparent)' },
  '.cm-pc-marker': { color: 'var(--ok, #1a7f37)', fontSize: '0.85em' },
  '.cm-pc-line': { backgroundColor: 'var(--pc-row, rgba(26, 127, 55, 0.12))', boxShadow: 'inset 3px 0 0 var(--ok, #1a7f37)' },
  '.cm-count-gutter .cm-gutterElement': {
    textAlign: 'right', padding: '0 10px 0 12px', fontVariantNumeric: 'tabular-nums', fontSize: '0.82em', color: 'var(--muted)',
  },
  '.cm-count-stale': { opacity: 0.4 },
});

/** Left to right: breakpoints (with ▶ for PC), line numbers are added by the editor, then counts. */
export function programGutters(lineNumbers: Extension): Extension {
  return [assemblyField, breakpointField, countField, currentLineField, breakpointGutter, lineNumbers, countGutter, theme];
}
