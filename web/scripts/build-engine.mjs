// Publishes the engine (src/MIXWasm) and copies its runtime files to public/engine/_framework.
import { execFileSync } from 'node:child_process';
import { cpSync, existsSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const project = resolve(web, '..', 'src', 'MIXWasm');
const target = join(web, 'public', 'engine', '_framework');

if (process.argv.includes('--if-missing') && existsSync(join(target, 'dotnet.js'))) {
  process.exit(0);
}

const out = mkdtempSync(join(tmpdir(), 'mixwasm-'));
try {
  execFileSync('dotnet', ['publish', project, '-c', 'Release', '-o', out, '--nologo'], { stdio: 'inherit' });
  rmSync(target, { recursive: true, force: true });
  cpSync(join(out, 'wwwroot', '_framework'), target, { recursive: true });
  console.log(`Engine copied to ${target}`);
} finally {
  rmSync(out, { recursive: true, force: true });
}
