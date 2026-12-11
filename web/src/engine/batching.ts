import type { MachineState } from './protocol';

/** Each run call should take about this long, so a Stop gets in quickly and the worker stays responsive. */
export const TARGET_BATCH_MS = 20;
export const MIN_BATCH = 50;
export const MAX_BATCH = 200_000;

/** The next batch size: doubled when the last one was quick, halved when it was slow. */
export function nextBatch(batch: number, elapsedMs: number): number {
  if (elapsedMs < TARGET_BATCH_MS / 2) return Math.min(batch * 2, MAX_BATCH);
  if (elapsedMs > TARGET_BATCH_MS * 2) return Math.max(Math.floor(batch / 2), MIN_BATCH);
  return batch;
}

/** Joins two states in order: output and messages from both, everything else from the later one. */
export function mergeStates(earlier: MachineState | undefined, later: MachineState): MachineState {
  if (!earlier) return later;
  const output: Partial<Record<number, string>> = { ...earlier.output };
  for (const [unit, text] of Object.entries(later.output)) {
    const u = Number(unit);
    output[u] = (output[u] ?? '') + (text ?? '');
  }
  return { ...later, output, messages: [...earlier.messages, ...later.messages] };
}
