import { expect, test, type Page } from '@playwright/test';

async function ready(page: Page) {
  await page.goto('/');
  await expect(page.locator('#status')).toHaveAttribute('data-run-status', 'idle', { timeout: 30_000 });
}

async function setSource(page: Page, text: string) {
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+A');
  await page.keyboard.press('Delete');
  await page.keyboard.insertText(text);
}

const statusText = (page: Page) => page.locator('[data-status-text]');
const time = (page: Page) => page.locator('[data-time-value]');

test('the time grows while a run goes on; Stop answers within 500 ms and Run goes on', async ({ page }) => {
  await ready(page);
  await setSource(page, 'L JMP L\n END L\n');
  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Running…');
  await expect(page.locator('[data-action="stop"]')).toBeEnabled();
  const first = await time(page).textContent();
  await expect(time(page)).not.toHaveText(first ?? '');            // progress arrives while it runs

  const t0 = Date.now();
  await page.keyboard.press('Escape');
  await expect(statusText(page)).toHaveText('Stopped at line 1.', { timeout: 500 });
  expect(Date.now() - t0).toBeLessThan(500);
  const stoppedAt = await time(page).textContent();
  await expect(page.locator('#registers tr', { hasText: 'PC' })).toContainText('0000');   // the machine can be read while stopped
  await expect(page.locator('#registers tr', { hasText: 'rJ' })).toContainText('+1');
  await expect(page.locator('.mem-row.mem-pc')).toContainText('JMP 0');               // and so can memory, at PC

  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Running…');
  await expect(time(page)).not.toHaveText(stoppedAt ?? '');        // it went on from where it stopped
  await page.locator('[data-action="stop"]').click();
  await expect(statusText(page)).toHaveText('Stopped at line 1.');
});

test('stepping moves the current line, and Run then halts', async ({ page }) => {
  await ready(page);
  await setSource(page, ' NOP\n NOP\n NOP\n HLT\n END 0\n');
  const pcLine = page.locator('#editor .cm-line.cm-pc-line');
  for (const line of [2, 3, 4]) {
    await page.locator('[data-action="step"]').click();
    await expect(statusText(page)).toHaveText(`Paused at line ${line}.`);
    await expect(pcLine).toHaveText(line === 4 ? ' HLT' : ' NOP');
  }
  await expect(time(page)).toHaveText('time: 3 u');
  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Halted.');
  await expect(time(page)).toHaveText('time: 4 u');
  await expect(page.locator('.cm-count-gutter')).toContainText('1 · 1u');
});

test('an edit makes the run stale', async ({ page }) => {
  await ready(page);
  await setSource(page, ' NOP\n HLT\n END 0\n');
  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Halted.');
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+Home');
  await page.keyboard.insertText('* x\n');
  await expect(statusText(page)).toHaveText('Source changed — Run or Step will assemble again.');
  await expect(page.locator('.cm-count-stale').first()).toBeVisible();
  await expect(page.locator('.cm-pc-line')).toHaveCount(0);
});

test('a breakpoint stops the run, Run goes on from it, and Run to end ignores it', async ({ page }) => {
  await ready(page);
  await setSource(page, ' ENT1 3\nL DEC1 1\n J1P L\n HLT\n END 0\n');
  await page.locator('[data-action="assemble"]').click();
  await expect(statusText(page)).toHaveText('Assembled. Ready to run.');
  await page.locator('.cm-breakpoint-gutter button[aria-label="Breakpoint on line 2"]').click();
  for (const _ of [1, 2, 3]) {
    await page.locator('[data-action="run"]').click();
    await expect(statusText(page)).toHaveText('Stopped at breakpoint, line 2.');
  }
  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Halted.');
  await expect(time(page)).toHaveText('time: 8 u');        // ENT1, 3 x (DEC1, J1P), HLT

  await page.locator('[data-action="run-to-end"]').click();  // after Halted, a run starts from the top
  await expect(statusText(page)).toHaveText('Halted.');
  await expect(time(page)).toHaveText('time: 8 u');
});

test('waiting for the terminal costs no time: only IN, OUT and HLT are counted (p.138)', async ({ page }) => {
  await ready(page);
  await setSource(page, ' IN 2000(19)\n OUT 2000(19)\n HLT\n END 0\n');
  await page.locator('[data-action="run"]').click();
  await expect(statusText(page)).toHaveText('Waiting for terminal input.');
  await page.waitForTimeout(300);                               // a reader who takes their time
  await page.locator('#terminal-input').fill('TYPED');
  await page.locator('#terminal-input').press('Enter');
  await expect(statusText(page)).toHaveText('Halted.');
  await expect(time(page)).toHaveText('time: 3 u');
});
