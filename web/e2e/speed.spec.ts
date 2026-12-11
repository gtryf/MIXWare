import { expect, test } from '@playwright/test';

// The browser should run Program P as fast as .NET did before the engine was sped up: 370 ms.
const TARGET_MS = 370;

test('Program P halts at the native time, and warm runs meet the speed target', async ({ page }) => {
  await page.goto('/');
  const status = page.locator('#status');
  await expect(status).toHaveAttribute('data-run-status', 'idle', { timeout: 30_000 });

  const runOnce = async () => {
    await page.locator('[data-action="run"]').click();
    await expect(status).toHaveAttribute('data-run-status', 'halted', { timeout: 30_000 });
    await expect(status.locator('[data-time-value]')).toHaveText('time: 190,899 u');   // the native engine's time
    const ms = Number(await status.getAttribute('data-run-ms'));
    await page.evaluate(() => (document.querySelector<HTMLElement>('#status')!.dataset.runStatus = ''));
    return ms;
  };

  const cold = await runOnce();
  const warm = [await runOnce(), await runOnce(), await runOnce()];
  console.log(`Program P in Chromium: cold ${cold.toFixed(0)} ms, warm ${warm.map((w) => w.toFixed(0)).join(' / ')} ms`);
  expect(Math.min(...warm)).toBeLessThanOrEqual(TARGET_MS);
});
