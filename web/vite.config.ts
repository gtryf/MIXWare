import { defineConfig } from 'vitest/config';

export default defineConfig({
  // The example programs live in ../Examples and are bundled as text.
  server: { fs: { allow: ['..'] } },
  worker: { format: 'es' },
  test: { include: ['src/**/*.test.ts'] },
});
