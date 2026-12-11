import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: 'e2e',
  timeout: 60_000,
  reporter: 'list',
  use: { baseURL: 'http://localhost:4173' },
  webServer: {
    command: 'npx vite preview --port 4173 --strictPort',
    url: 'http://localhost:4173',
    reuseExistingServer: true,
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] }, testIgnore: /speed\.spec/ },
    // The speed gate runs after the rest, alone: tests running beside it would slow it down.
    { name: 'firefox', use: { ...devices['Desktop Firefox'] }, testIgnore: /speed\.spec/ },
    { name: 'speed', use: { ...devices['Desktop Chrome'] }, testMatch: /speed\.spec/, dependencies: ['chromium', 'firefox'] },
  ],
});
