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

const collapse = (s: string) => s.trim().replace(/ +/g, ' ');

test('Program P prints the table of p.147 on one page', async ({ page }) => {
  await ready(page);
  await page.locator('[data-action="run"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Halted.');
  const pages = page.locator('#printer .printer-page');
  await expect(pages).toHaveCount(1);                       // IOC 0 at the start makes no blank page
  const lines = (await pages.first().textContent())!.split('\n').filter((l) => l.trim());
  expect(collapse(lines[0])).toBe('FIRST FIVE HUNDRED PRIMES');
  expect(collapse(lines[1])).toBe('0002 0233 0547 0877 1229 1597 1993 2371 2749 3187');
  expect(collapse(lines[lines.length - 1])).toBe('0229 0541 0863 1223 1583 1987 2357 2741 3181 3571');
});

test('a program that reads the terminal pauses, takes a line and goes on', async ({ page }) => {
  await ready(page);
  await setSource(page, ' IN 2000(19)\n OUT 2000(19)\n HLT\n END 0\n');
  await page.locator('[data-action="run"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Waiting for terminal input.');
  const input = page.locator('#terminal-input');
  await expect(input).toBeFocused();
  await input.fill('HELLO MIX');
  await input.press('Enter');
  await expect(page.locator('[data-status-text]')).toHaveText('Halted.');
  await expect(page.locator('[data-terminal-output]')).toContainText('HELLO MIX');
  await expect(page.locator('[data-terminal-form]')).toBeHidden();
});

test('after a step the registers that changed are marked', async ({ page }) => {
  await ready(page);
  await setSource(page, ' ENTA 5\n ENT1 3\n HLT\n END 0\n');
  await page.locator('[data-action="step"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Paused at line 2.');
  await page.locator('[data-action="step"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Paused at line 3.');
  const changed = page.locator('#registers tr.changed th');
  await expect(changed).toHaveText(['rI1', 'PC']);
  await expect(page.locator('#registers tr', { hasText: 'rA' })).toContainText('+5');
});

test('memory shows the words with PC marked, and a tape shows what was written', async ({ page }) => {
  await ready(page);
  await setSource(page, ' ENTA 7\n STA 2000\n OUT 2000(3)\n HLT\n END 0\n');
  await page.locator('[data-action="step"]').click();
  const pcRow = page.locator('.mem-row.mem-pc');
  await expect(pcRow).toContainText('0001');
  await expect(pcRow).toContainText('STA 2000');
  await page.locator('[data-action="run"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Halted.');
  await page.locator('[data-block-unit]').selectOption('3');
  await page.locator('[data-show-contents]').click();
  await expect(page.locator('[data-block-dump]')).toContainText('0000  + 00 00 00 00 07  +7');
});
