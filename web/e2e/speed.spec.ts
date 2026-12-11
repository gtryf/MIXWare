import { expect, test } from '@playwright/test';

// The browser should run Program P as fast as .NET did before the engine was sped up: 370 ms.
const TARGET_MS = 370;

test('Program P halts at the native time, and warm runs meet the speed target', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('#engine-status')).toHaveText('Engine ready: HLT assembled.', { timeout: 30_000 });

  const result = page.locator('#run-p-result');
  const runOnce = async () => {
    await page.locator('#run-p').click();
    await expect(result).toHaveAttribute('data-stop', 'halted', { timeout: 30_000 });
    const ms = Number(await result.getAttribute('data-ms'));
    expect(await result.getAttribute('data-time')).toBe('190899');   // the native engine's time
    await page.evaluate(() => {
      const r = document.querySelector<HTMLElement>('#run-p-result')!;
      delete r.dataset.stop;
    });
    return ms;
  };

  const cold = await runOnce();
  const warm = [await runOnce(), await runOnce(), await runOnce()];
  const best = Math.min(...warm);
  console.log(`Program P in Chromium: cold ${cold.toFixed(0)} ms, warm ${warm.map((w) => w.toFixed(0)).join(' / ')} ms`);
  expect(best).toBeLessThanOrEqual(TARGET_MS);
});

test('the page answers while the machine runs, and Stop returns within 500 ms', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('#engine-status')).toHaveText('Engine ready: HLT assembled.', { timeout: 30_000 });

  await page.locator('#loop').click();
  await expect(page.locator('#loop-result')).toContainText('Running:');   // progress arrives while it runs
  for (let i = 0; i < 3; i++) await page.locator('#tick').click();
  await expect(page.locator('#ticks')).toHaveText('3');

  const t0 = Date.now();
  await page.locator('#stop').click();
  await expect(page.locator('#loop-result')).toHaveAttribute('data-stop', 'stopped', { timeout: 500 });
  expect(Date.now() - t0).toBeLessThan(500);
});
