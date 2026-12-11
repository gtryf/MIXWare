import type { MachineState, Reg } from '../engine/protocol';
import type { StoreState } from '../state';

interface Row {
  name: string;
  value: string;
  title?: string;
}

const pad = (n: number) => String(n).padStart(2, '0');
export const formatReg = (r: Reg) => `${r.sign} ${r.bytes.map(pad).join(' ')}`;

function rows(m: MachineState): Row[] {
  const reg = (name: string, r: Reg): Row => ({ name, value: `${formatReg(r)}   ${r.sign === '-' ? '-' : '+'}${Math.abs(r.value)}` });
  return [
    reg('rA', m.a),
    reg('rX', m.x),
    ...m.i.map((r, k) => reg(`rI${k + 1}`, r)),
    reg('rJ', m.j),
    { name: 'Overflow', value: m.overflow ? 'on' : 'off' },
    { name: 'Comparison', value: m.comparison.toUpperCase() },
    { name: 'PC', value: String(m.pc).padStart(4, '0') },
  ];
}

/** Shows the registers; what changed since the previous stop is marked. */
export class RegistersPanel {
  private previous: Map<string, string> | null = null;
  private shown: MachineState | null = null;

  constructor(private readonly root: HTMLElement) {}

  render(s: StoreState): void {
    const m = s.machine;
    if (s.runStatus === 'running' || m === this.shown) return;
    const table = this.root.querySelector<HTMLTableSectionElement>('tbody')!;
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
        const changed = before !== null && before.get(r.name) !== r.value;
        if (changed) tr.className = 'changed';
        const th = document.createElement('th');
        th.scope = 'row';
        th.textContent = r.name;
        const td = document.createElement('td');
        td.textContent = r.value;
        if (changed) td.title = `Was ${before!.get(r.name)}`;
        tr.append(th, td);
        return tr;
      }),
    );
    this.previous = new Map(now.map((r) => [r.name, r.value]));
    this.shown = m;
  }
}
