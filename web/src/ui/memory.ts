import type { MachineClient } from '../engine/machine-client';
import type { MemoryRow } from '../engine/protocol';
import type { StoreState } from '../state';

export const MEMORY_SIZE = 4000;
const ROW_PX = 20;
const OVERSCAN = 10;

const pad = (n: number) => String(n).padStart(2, '0');
export function formatRow(r: MemoryRow): string[] {
  return [
    String(r.location).padStart(4, '0'),
    `${r.sign} ${r.bytes.map(pad).join(' ')}`,
    `${r.value < 0 || r.sign === '-' ? '-' : '+'}${Math.abs(r.value)}`,
    r.disassembly,
  ];
}

/**
 * The 4000 words, as the book lays them out: location, sign and bytes, value, instruction.
 * Only the rows in view exist, fetched from the engine by range at every stop.
 */
export class MemoryPanel {
  private readonly viewport: HTMLElement;
  private readonly body: HTMLElement;
  private readonly follow: HTMLInputElement;
  private rows = new Map<number, MemoryRow>();
  private pc = -1;
  private generation = 0;
  private live = false;

  constructor(root: HTMLElement, private readonly client: MachineClient) {
    this.viewport = root.querySelector<HTMLElement>('[data-memory-viewport]')!;
    this.body = root.querySelector<HTMLElement>('[data-memory-rows]')!;
    this.follow = root.querySelector<HTMLInputElement>('[data-follow-pc]')!;
    this.body.style.height = `${MEMORY_SIZE * ROW_PX}px`;
    this.viewport.addEventListener('scroll', () => void this.fetchVisible());
    this.follow.addEventListener('change', () => this.follow.checked && this.scrollToPc());
  }

  render(s: StoreState): void {
    if (s.runStatus === 'running') return;
    const live = s.machine !== null;
    const pc = s.machine?.pc ?? -1;
    const fresh = this.shownMachine !== s.machine;
    if (!fresh) return;
    this.shownMachine = s.machine;
    this.live = live;
    this.pc = pc;
    this.rows.clear();
    this.generation++;
    if (!live) {
      this.draw();
      return;
    }
    if (this.follow.checked) this.scrollToPc();
    void this.fetchVisible();
  }

  private shownMachine: StoreState['machine'] | undefined = undefined;

  private range(): [number, number] {
    const first = Math.max(0, Math.floor(this.viewport.scrollTop / ROW_PX) - OVERSCAN);
    const count = Math.min(MEMORY_SIZE - first, Math.ceil(this.viewport.clientHeight / ROW_PX) + 2 * OVERSCAN);
    return [first, count];
  }

  private scrollToPc(): void {
    if (this.pc < 0 || this.pc >= MEMORY_SIZE) return;
    const top = this.pc * ROW_PX;
    const { scrollTop, clientHeight } = this.viewport;
    if (top < scrollTop || top + ROW_PX > scrollTop + clientHeight) this.viewport.scrollTop = top - clientHeight / 3;
  }

  private async fetchVisible(): Promise<void> {
    if (!this.live) return;
    const [first, count] = this.range();
    const missing = [...Array(count).keys()].map((k) => first + k).filter((a) => !this.rows.has(a));
    if (missing.length > 0) {
      const generation = this.generation;
      const from = Math.min(...missing);
      const rows = await this.client.memory(from, Math.max(...missing) - from + 1).catch(() => [] as MemoryRow[]);
      if (generation !== this.generation) return;   // a newer stop came in meanwhile
      for (const r of rows) this.rows.set(r.location, r);
    }
    this.draw();
  }

  private draw(): void {
    const [first, count] = this.range();
    const items: HTMLElement[] = [];
    for (let a = first; a < first + count; a++) {
      const r = this.rows.get(a);
      if (!r) continue;
      const row = document.createElement('div');
      row.className = 'mem-row' + (a === this.pc ? ' mem-pc' : '');
      row.setAttribute('role', 'row');
      row.style.top = `${a * ROW_PX}px`;
      if (a === this.pc) row.setAttribute('aria-current', 'location');
      for (const text of formatRow(r)) {
        const cell = document.createElement('span');
        cell.setAttribute('role', 'cell');
        cell.textContent = text;
        row.append(cell);
      }
      items.push(row);
    }
    this.body.replaceChildren(...items);
  }
}
