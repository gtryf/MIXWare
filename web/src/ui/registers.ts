import type { MachineState, Reg } from '../engine/protocol';
import type { StoreState } from '../state';

/** What each register is for, said on hover. */
const HELP: Record<string, string> = {
  rA: 'Register A, the accumulator: a sign and five bytes. Arithmetic works on it, and most loads and stores go through it.',
  rX: 'Register X, the extension: a sign and five bytes. MUL, DIV and the shifts SLAX, SRAX, SLC and SRC treat rA and rX as one register.',
  rIn: 'An index register: a sign and two bytes. An instruction with this index adds it to its address.',
  rJ: 'Register J: every jump that is taken, except JSJ, puts the location after it here, so a subroutine can return.',
  PC: 'The location of the next instruction.',
  Overflow: 'The overflow toggle: lit when a result did not fit. JOV and JNOV test it, and leave it off.',
  Comparison: 'The comparison indicator, set by the CMP instructions to L, E or G; JL, JE, JG, JGE, JNE and JLE test it.',
};

interface Row {
  name: string;
  /** What is compared between stops, and said in the "Was …" note. */
  value: string;
  cell: () => Node[];
  wide?: boolean;
}

const pad = (n: number) => String(n).padStart(2, '0');
export const formatReg = (r: Reg) => `${r.sign} ${r.bytes.map(pad).join(' ')}`;

const span = (className: string, text: string, hidden = false) => {
  const s = Object.assign(document.createElement('span'), { className, textContent: text });
  if (hidden) s.setAttribute('aria-hidden', 'true');
  return s;
};

/** Lamps for an indicator, as Fig. 13 draws them: the one that is lit, and the words for it to a screen reader. */
function lamps(labels: [string, string][], lit: string): Node[] {
  const box = span('lamps', '', true);
  box.append(...labels.map(([word, letter]) => span(word === lit ? 'lamp on' : 'lamp', letter)));
  return [box, span('visually-hidden', lit)];
}

/** A register as the book draws it: a box for the sign and one for each byte. */
function cells(r: Reg): Node {
  const box = span('cells', '');
  box.append(span('cell sign', r.sign), ...r.bytes.map((b) => span('cell', pad(b))));
  return box;
}

function rows(m: MachineState): Row[] {
  const reg = (name: string, r: Reg, wide = false): Row => {
    const value = `${r.sign === '-' ? '-' : '+'}${Math.abs(r.value)}`;
    return { name, wide, value: `${formatReg(r)}   ${value}`, cell: () => [cells(r), document.createTextNode(' '), span('reg-value', value)] };
  };
  const comparison = m.comparison.toUpperCase();
  const overflow = m.overflow ? 'on' : 'off';
  return [
    reg('rA', m.a, true),
    reg('rX', m.x, true),
    ...m.i.map((r, k) => reg(`rI${k + 1}`, r)),
    reg('rJ', m.j),
    { name: 'PC', value: String(m.pc).padStart(4, '0'), cell: () => [span('pc', String(m.pc).padStart(4, '0'))] },
    { name: 'Overflow', value: overflow, cell: () => [span(m.overflow ? 'lamp on' : 'lamp', 'OV', true), span('reg-value', overflow)], wide: true },
    { name: 'Comparison', value: comparison, cell: () => lamps([['LESS', 'L'], ['EQUAL', 'E'], ['GREATER', 'G']], comparison), wide: true },
  ];
}

/** Shows the registers as a front panel; what changed since the previous stop is marked. */
export class RegistersPanel {
  private previous: Map<string, string> | null = null;
  private shown: MachineState | null = null;

  constructor(private readonly root: HTMLElement) {}

  render(s: StoreState): void {
    const m = s.machine;
    if (s.runStatus === 'running' || m === this.shown) return;
    const table = this.root.querySelector<HTMLTableSectionElement>('tbody')!;
    const empty = this.root.querySelector<HTMLElement>('[data-registers-empty]');
    if (empty) empty.hidden = m !== null;
    if (!m) {
      table.replaceChildren();
      this.previous = null;
      this.shown = null;
      return;
    }
    const now = rows(m);
    const before = s.runStatus === 'idle' ? null : this.previous;   // a fresh machine has nothing to compare with
    table.replaceChildren(
      ...now.map((r) => {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        const changed = before !== null && before.get(r.name) !== r.value;
        tr.className = [r.wide ? 'wide' : '', changed ? 'changed' : ''].filter(Boolean).join(' ');
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = r.name;
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.append(...r.cell());
        tr.dataset.help = changed ? `${HELP[r.name.replace(/\d$/, 'n')]} Changed since the last stop; it was ${before!.get(r.name)}.` : HELP[r.name.replace(/\d$/, 'n')];
        tr.append(th, td);
        return tr;
      }),
    );
    this.previous = new Map(now.map((r) => [r.name, r.value]));
    this.shown = m;
  }
}
