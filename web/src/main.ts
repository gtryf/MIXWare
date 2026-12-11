import primes from '../../Examples/primes.mixal?raw';
import { createEditor } from './editor/editor';
import { WorkerMachineClient } from './engine/machine-client';

const status = document.querySelector<HTMLElement>('#engine-status')!;
const runP = document.querySelector<HTMLButtonElement>('#run-p')!;
const result = document.querySelector<HTMLElement>('#run-p-result')!;
const loop = document.querySelector<HTMLButtonElement>('#loop')!;
const stop = document.querySelector<HTMLButtonElement>('#stop')!;
const loopResult = document.querySelector<HTMLElement>('#loop-result')!;
const assemble = document.querySelector<HTMLButtonElement>('#assemble')!;
const assembleResult = document.querySelector<HTMLElement>('#assemble-result')!;
const editor = createEditor(document.querySelector<HTMLElement>('#editor')!, primes, {
  onChange: (stale) => (assembleResult.textContent = stale ? 'Source changed.' : ''),
});
const tick = document.querySelector<HTMLButtonElement>('#tick')!;
const ticks = document.querySelector<HTMLOutputElement>('#ticks')!;

const client = new WorkerMachineClient((message) => (status.textContent = message));

tick.addEventListener('click', () => (ticks.value = String(Number(ticks.value) + 1)));

async function start(): Promise<void> {
  try {
    await client.whenReady();
    const r = await client.assemble(' HLT\n END 0\n', {});
    status.textContent = r.ok ? 'Engine ready: HLT assembled.' : `Engine ready, but HLT did not assemble: ${r.errors[0]?.text}`;
    runP.disabled = false;
    loop.disabled = false;
    assemble.disabled = false;
  } catch (e) {
    status.textContent = `The engine did not start: ${e instanceof Error ? e.message : String(e)}`;
  }
}

runP.addEventListener('click', async () => {
  runP.disabled = true;
  result.textContent = 'Running…';
  const asm = await client.assemble(primes, {});
  if (!asm.ok) {
    result.textContent = `Assembly failed: ${asm.errors[0]?.text}`;
    runP.disabled = false;
    return;
  }
  const t0 = performance.now();
  const state = await client.run({ stopAtBreakpoints: true }, () => {});
  const ms = performance.now() - t0;
  result.dataset.ms = ms.toFixed(1);
  result.dataset.stop = state.stop;
  result.dataset.time = String(state.time);
  result.textContent = `${state.stop}, ${state.time.toLocaleString('en-US')} u, in ${ms.toFixed(0)} ms`;
  runP.disabled = false;
});

void start();

loop.addEventListener('click', async () => {
  loop.disabled = true;
  stop.disabled = false;
  await client.assemble('L JMP L\n END L\n', {});
  loopResult.textContent = 'Running…';
  const state = await client.run({ stopAtBreakpoints: true }, (s) => (loopResult.textContent = `Running: ${s.time.toLocaleString('en-US')} u`));
  loopResult.dataset.stop = state.stop;
  loopResult.textContent = `${state.stop} at ${state.time.toLocaleString('en-US')} u`;
  stop.disabled = true;
  loop.disabled = false;
});

stop.addEventListener('click', () => client.stop());

assemble.addEventListener('click', async () => {
  const r = await client.assemble(editor.getSource(), {});
  editor.showAssembly(r);
  assembleResult.textContent = r.ok ? 'Assembled.' : `${r.errors.length} error(s).`;
  if (!r.ok) editor.focusFirstError();
});
