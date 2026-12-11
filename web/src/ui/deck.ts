import { EditorState, RangeSetBuilder } from '@codemirror/state';
import { Decoration, EditorView, ViewPlugin, drawSelection, keymap, lineNumbers, type DecorationSet, type ViewUpdate } from '@codemirror/view';
import { defaultKeymap, history, historyKeymap } from '@codemirror/commands';

// The card deck for the reader (unit 16): one card a line, 80 columns. The engine cuts a longer
// line at column 80, so what falls past it is marked.
export const CARD_COLUMNS = 80;

const past = Decoration.mark({ class: 'cm-past-card', attributes: { title: 'Past column 80: the card reader does not read this' } });

function marks(view: EditorView): DecorationSet {
  const builder = new RangeSetBuilder<Decoration>();
  for (const { from, to } of view.visibleRanges) {
    for (let pos = from; pos <= to; ) {
      const line = view.state.doc.lineAt(pos);
      if (line.length > CARD_COLUMNS) builder.add(line.from + CARD_COLUMNS, line.to, past);
      pos = line.to + 1;
    }
  }
  return builder.finish();
}

const pastColumn80 = ViewPlugin.fromClass(
  class {
    decorations: DecorationSet;
    constructor(view: EditorView) {
      this.decorations = marks(view);
    }
    update(u: ViewUpdate) {
      if (u.docChanged || u.viewportChanged) this.decorations = marks(u.view);
    }
  },
  { decorations: (v) => v.decorations },
);

const theme = EditorView.theme({
  '&': { color: 'var(--fg)', backgroundColor: 'var(--surface)', maxHeight: '12rem' },
  '.cm-scroller': { fontFamily: 'var(--mono)', overflow: 'auto' },
  // The ruler: a thin line after column 80 of the text.
  '.cm-content': {
    caretColor: 'var(--fg)',
    backgroundImage: 'linear-gradient(to right, transparent calc(80ch + 6px), var(--line) calc(80ch + 6px), var(--line) calc(80ch + 7px), transparent calc(80ch + 7px))',
  },
  '.cm-cursor, .cm-dropCursor': { borderLeftColor: 'var(--fg)' },
  // As specific as CodeMirror's own rule, which paints a fixed light colour whatever the theme.
  '&.cm-focused > .cm-scroller > .cm-selectionLayer .cm-selectionBackground, .cm-selectionLayer .cm-selectionBackground': { backgroundColor: 'var(--selection)' },
  '.cm-gutters': { backgroundColor: 'var(--gutter)', color: 'var(--muted)', borderRight: '1px solid var(--line)' },
  '.cm-past-card': { backgroundColor: 'var(--past-card)', textDecoration: 'line-through' },
});

export interface Deck {
  getText(): string;
  setText(text: string): void;
}

export function createDeck(root: HTMLElement, onChange: (text: string) => void): Deck {
  const where = root.querySelector<HTMLElement>('[data-deck-position]')!;
  const count = root.querySelector<HTMLElement>('[data-deck-count]')!;
  let silent = false;
  const describe = (state: EditorState) => {
    const head = state.selection.main.head;
    const line = state.doc.lineAt(head);
    where.textContent = `card ${line.number}, column ${head - line.from + 1}`;
    const cards = state.doc.toString() === '' ? 0 : state.doc.lines - (state.doc.line(state.doc.lines).length === 0 ? 1 : 0);
    count.textContent = `${cards} card${cards === 1 ? '' : 's'}`;
  };
  const extensions = [
    lineNumbers(), history(), drawSelection(), pastColumn80, theme,
    keymap.of([...defaultKeymap, ...historyKeymap]),
    EditorView.contentAttributes.of({ 'aria-label': 'Card deck, unit 16, 80 columns a card', tabindex: '0' }),
    EditorView.updateListener.of((u) => {
      if (u.docChanged || u.selectionSet) describe(u.state);
      if (u.docChanged && !silent) onChange(u.state.doc.toString());
    }),
  ];
  const view = new EditorView({ parent: root.querySelector<HTMLElement>('[data-deck-editor]')!, state: EditorState.create({ doc: '', extensions }) });
  describe(view.state);
  return {
    getText: () => view.state.doc.toString(),
    setText(text) {
      silent = true;
      view.setState(EditorState.create({ doc: text, extensions }));
      silent = false;
      describe(view.state);
    },
  };
}
