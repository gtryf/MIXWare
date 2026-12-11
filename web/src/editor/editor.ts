import { defaultKeymap, history, historyKeymap } from '@codemirror/commands';
import { HighlightStyle, bracketMatching, syntaxHighlighting } from '@codemirror/language';
import { diagnosticCount, forEachDiagnostic, lintKeymap, setDiagnostics, setDiagnosticsEffect, type Diagnostic } from '@codemirror/lint';
import { highlightSelectionMatches, searchKeymap } from '@codemirror/search';
import { EditorState, type Text } from '@codemirror/state';
import { tags } from '@lezer/highlight';
import { EditorView, drawSelection, highlightActiveLine, keymap, lineNumbers } from '@codemirror/view';
import type { AssembleResult, LineCount } from '../engine/protocol';
import {
  assemblyField, breakpointField, breakpointLines, markStale, programGutters, setAssembly, setBreakpoints, setCounts,
  setCurrentLine, toggleBreakpoint,
} from './gutters';
import { mixal } from './mixal-language';

export interface EditorEvents {
  /** The text changed; stale tells whether a run on screen no longer belongs to it. */
  onChange?: (stale: boolean) => void;
  onBreakpointsChange?: (lines: number[]) => void;
}

export interface Editor {
  view: EditorView;
  getSource(): string;
  /** Marks the errors and warnings and learns which lines hold instructions. */
  showAssembly(result: AssembleResult): void;
  /** Shows each line's count and units and the line PC is on. */
  showRun(run: { counts: LineCount[]; line?: number | null } | null): void;
  breakpoints(): number[];
  setBreakpoints(lines: number[]): void;
  isStale(): boolean;
  focusFirstError(): void;
  /** The deck changed: counts dim and the current line goes, as after an edit to the text. */
  markStale(): void;
  /** Replaces the text, as for another program: no breakpoints, marks or counts carry over. */
  load(text: string): void;
}

/** Diagnostics at a 1-based line and column; column 0, or a column past the line, marks the whole line. */
export function toDiagnostics(doc: Text, result: AssembleResult): Diagnostic[] {
  const mark = (d: { line: number; column: number; text: string }, severity: 'error' | 'warning'): Diagnostic | null => {
    if (d.line < 1 || d.line > doc.lines) return null;
    const line = doc.line(d.line);
    let from = line.from;
    let to = line.to;
    if (d.column > 0 && d.column <= line.length) {
      from = line.from + d.column - 1;
      const rest = line.text.slice(d.column - 1);
      const word = /^[^\s,()+\-*/:=]+/.exec(rest);
      to = from + (word ? word[0].length : 1);
    }
    return { from, to, severity, message: d.text };
  };
  return [
    ...result.errors.map((e) => mark(e, 'error')),
    ...result.warnings.map((w) => mark(w, 'warning')),
  ].filter((d): d is Diagnostic => d !== null);
}

// Colours come from the page's custom properties, so light and dark follow the reader's system theme.
const highlight = HighlightStyle.define([
  { tag: tags.lineComment, color: 'var(--tok-comment)' },
  { tag: [tags.labelName, tags.definition(tags.labelName)], color: 'var(--tok-label)' },
  { tag: tags.processingInstruction, color: 'var(--tok-pseudo)' },
  { tag: tags.keyword, color: 'var(--tok-op)' },
  { tag: tags.number, color: 'var(--tok-number)' },
  { tag: tags.string, color: 'var(--tok-string)' },
  { tag: tags.invalid, color: 'var(--tok-invalid)', textDecoration: 'underline wavy' },
]);

const surface = EditorView.theme({
  '&': { color: 'var(--fg)', backgroundColor: 'var(--surface)' },
  '.cm-content': { caretColor: 'var(--fg)' },
  '.cm-cursor': { borderLeftColor: 'var(--fg)' },
  '.cm-gutters': { backgroundColor: 'var(--gutter)', color: 'var(--muted)', borderRight: '1px solid var(--line)' },
  '.cm-activeLine': { backgroundColor: 'var(--active-line)' },
  '.cm-activeLineGutter': { backgroundColor: 'var(--active-line)' },
  // As specific as CodeMirror's own rule, which paints a fixed light colour whatever the theme.
  '&.cm-focused > .cm-scroller > .cm-selectionLayer .cm-selectionBackground, .cm-selectionLayer .cm-selectionBackground': { backgroundColor: 'var(--selection)' },
});

// Error marks belong to the text they were made for: any edit clears them.
const clearDiagnosticsOnEdit = EditorState.transactionExtender.of((tr) =>
  tr.docChanged && diagnosticCount(tr.startState) > 0 ? { effects: setDiagnosticsEffect.of([]) } : null,
);

export function createEditor(parent: HTMLElement, doc: string, events: EditorEvents = {}): Editor {
  const toggleOnCursorLine = (view: EditorView) => {
    view.dispatch({ effects: toggleBreakpoint.of(view.state.selection.main.head) });
    return true;
  };

  let loading = false;
  let locations = new Map<number, number[]>();   // source line -> the locations it assembled to
  const extensions = [
    programGutters(lineNumbers()),
    EditorState.tabSize.of(8),   // the examples line their columns up with tabs of 8
    history(),
    drawSelection(),
    highlightActiveLine(),
    bracketMatching(),
    highlightSelectionMatches(),
    mixal,
    syntaxHighlighting(highlight),
    surface,
    clearDiagnosticsOnEdit,
    keymap.of([{ key: 'Mod-b', run: toggleOnCursorLine }, ...defaultKeymap, ...historyKeymap, ...searchKeymap, ...lintKeymap]),
    EditorView.contentAttributes.of({ 'aria-label': 'MIXAL source', tabindex: '0' }),
    EditorView.updateListener.of((update) => {
      if (loading) return;
      if (update.docChanged) events.onChange?.(update.state.field(assemblyField).stale);
      if (update.startState.field(breakpointField) !== update.state.field(breakpointField)) {
        events.onBreakpointsChange?.(breakpointLines(update.state));
      }
    }),
  ];
  const view = new EditorView({ parent, state: EditorState.create({ doc, extensions }) });

  return {
    view,
    getSource: () => view.state.doc.toString(),
    showAssembly(result) {
      locations = new Map(result.lines.map((l) => [l.line, l.addresses]));
      view.dispatch(setDiagnostics(view.state, toDiagnostics(view.state.doc, result)));
      view.dispatch({
        effects: [setAssembly.of(result.lines.filter((l) => l.executable).map((l) => l.line)), setCounts.of(null)],
      });
    },
    showRun(run) {
      const counts = run?.counts.map((c) => ({ ...c, locations: locations.get(c.line) ?? [] })) ?? null;
      view.dispatch({ effects: [setCounts.of(counts), setCurrentLine.of(run?.line ?? null)] });
    },
    breakpoints: () => breakpointLines(view.state),
    setBreakpoints: (lines) => view.dispatch({ effects: setBreakpoints.of(lines) }),
    isStale: () => view.state.field(assemblyField).stale,
    focusFirstError() {
      let first: number | undefined;
      forEachDiagnostic(view.state, (d, from) => {
        if (d.severity === 'error' && first === undefined) first = from;
      });
      if (first !== undefined) view.dispatch({ selection: { anchor: first }, scrollIntoView: true });
      view.focus();
    },
    markStale: () => view.dispatch({ effects: markStale.of(null) }),
    load(text) {
      loading = true;
      view.setState(EditorState.create({ doc: text, extensions }));
      loading = false;
    },
  };
}
