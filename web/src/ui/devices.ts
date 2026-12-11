import type { MachineClient } from '../engine/machine-client';
import type { StoreState } from '../state';
import { formatRow } from './memory';

const UNIT_NAMES: Record<number, string> = Object.fromEntries([
  ...Array.from({ length: 8 }, (_, k) => [k, `Tape ${k + 1} (unit ${k})`]),
  ...Array.from({ length: 8 }, (_, k) => [k + 8, `Disk ${k + 1} (unit ${k + 8})`]),
]);

/** Card punch (17) and paper tape (20) as text; a tape or disk on request. */
export class DevicesPanel {
  private readonly unit: HTMLSelectElement;
  private readonly dump: HTMLElement;

  constructor(private readonly root: HTMLElement, private readonly client: MachineClient) {
    this.unit = root.querySelector<HTMLSelectElement>('[data-block-unit]')!;
    this.dump = root.querySelector<HTMLElement>('[data-block-dump]')!;
    this.unit.replaceChildren(
      ...Object.entries(UNIT_NAMES).map(([u, name]) => Object.assign(document.createElement('option'), { value: u, textContent: name })),
    );
    root.querySelector<HTMLButtonElement>('[data-show-contents]')!.addEventListener('click', () => void this.show());
  }

  private async show(): Promise<void> {
    const unit = Number(this.unit.value);
    try {
      const words = await this.client.deviceDump(unit);
      this.dump.textContent = words.length === 0
        ? `${UNIT_NAMES[unit]} is empty.`
        : words.map((w) => formatRow(w).slice(0, 3).join('  ')).join('\n');
    } catch (e) {
      this.dump.textContent = e instanceof Error ? e.message : String(e);
    }
  }

  render(s: StoreState): void {
    const text = (unit: number) => (s.output[unit] ?? '').replace(/\r\n/g, '\n');
    this.root.querySelector<HTMLElement>('[data-punch]')!.textContent = text(17);
    this.root.querySelector<HTMLElement>('[data-paper-tape]')!.textContent = text(20);
    if (s.machine === null || s.runStatus === 'idle') this.dump.textContent = '';   // a fresh machine: tapes are empty
  }
}
