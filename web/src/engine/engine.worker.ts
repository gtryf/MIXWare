// Runs the engine (MIXLib through MIXSession, compiled to WebAssembly) off the page's thread.
import { mergeStates, nextBatch } from './batching';
import type { FromWorker, MachineState, Request, Response, ToWorker } from './protocol';

const post = (message: FromWorker) => (self as unknown as Worker).postMessage(message);

let handleJson: (json: string) => string;

async function start(): Promise<void> {
  const url = new URL(`${import.meta.env.BASE_URL}engine/_framework/dotnet.js`, self.location.href).href;
  const { dotnet } = await import(/* @vite-ignore */ url);
  const runtime = await dotnet.create();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  handleJson = exports.Engine.Handle;
}

function handle(request: Request): Response {
  return JSON.parse(handleJson(JSON.stringify(request))) as Response;
}

let batch = 500;
let running = false;
let stopRequested = false;

const yieldToMessages = () => new Promise<void>((resolve) => setTimeout(resolve, 0));

// Runs in batches until the machine stops for any reason but the budget, posting progress at
// most every 100 ms. Output from every batch reaches the page exactly once, in order.
async function run(id: number, stopAtBreakpoints: boolean): Promise<void> {
  running = true;
  stopRequested = false;
  let pending: MachineState | undefined;
  let lastPost = performance.now();
  try {
    for (;;) {
      if (stopRequested) {
        const stopped = handle({ id, op: 'stop' });
        post({ kind: 'response', response: { ...stopped, state: stopped.state && mergeStates(pending, stopped.state) } });
        return;
      }
      const t0 = performance.now();
      const response = handle({ id, op: 'run', maxSteps: batch, stopAtBreakpoints });
      batch = nextBatch(batch, performance.now() - t0);
      if (!response.ok || !response.state) {
        post({ kind: 'response', response });
        return;
      }
      pending = mergeStates(pending, response.state);
      if (response.state.stop !== 'budget') {
        post({ kind: 'response', response: { ...response, state: pending } });
        return;
      }
      if (performance.now() - lastPost >= 100) {
        post({ kind: 'progress', id, state: pending });
        pending = undefined;
        lastPost = performance.now();
      }
      await yieldToMessages();
    }
  } finally {
    running = false;
  }
}

const ready = start();
ready.then(
  () => post({ kind: 'ready' }),
  (e: unknown) => post({ kind: 'failed', error: e instanceof Error ? e.message : String(e) }),
);

// A listener, not self.onmessage: with onmessage set before it starts, the .NET runtime
// never finishes starting.
self.addEventListener('message', async (event: MessageEvent<ToWorker>) => {
  const message = event.data;
  if (message.kind === 'stop') {
    if (running) stopRequested = true;
    return;
  }
  await ready;
  if (message.kind === 'run') {
    void run(message.id, message.stopAtBreakpoints);
  } else {
    post({ kind: 'response', response: handle(message.request) });
  }
});
