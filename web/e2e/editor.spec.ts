import { expect, test, type Page } from '@playwright/test';

async function ready(page: Page) {
  await page.goto('/');
  await expect(page.locator('#status')).toHaveAttribute('data-run-status', 'idle', { timeout: 30_000 });
}

// CodeMirror hides its gutters from assistive technology, so the markers are found by their label;
// the keyboard way to a breakpoint is Ctrl+B.
async function setSource(page: Page, text: string) {
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+A');
  await page.keyboard.press('Delete');
  await page.keyboard.insertText(text);
}

test('an undefined symbol is marked at its column', async ({ page }) => {
  await ready(page);
  await setSource(page, ' LDA 1+FOO\n HLT\n END 0\n');
  await page.locator('[data-action="assemble"]').click();
  const mark = page.locator('.cm-lintRange-error');
  await expect(mark).toHaveText('FOO');
  await expect(page.locator('[data-status-text]')).toHaveText('Assembly failed: 1 error. Line 1: ATOM: Undefined symbol: FOO');
});

test('a breakpoint goes only on code, and moves when a line is inserted above it', async ({ page }) => {
  await ready(page);
  await setSource(page, 'X EQU 5\n NOP\n HLT\n END 0\n');
  await page.locator('[data-action="assemble"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Assembled. Ready to run.');

  await expect(page.locator('.cm-breakpoint-gutter button[aria-label="Breakpoint on line 1"]')).toHaveCount(0);   // EQU
  const onHlt = page.locator('.cm-breakpoint-gutter button[aria-label="Breakpoint on line 3"]');
  await onHlt.click();
  await expect(onHlt).toHaveAttribute('aria-pressed', 'true');

  await page.locator('#editor .cm-line').first().click();
  await page.keyboard.press('Home');
  await page.keyboard.insertText('* new line\n');
  await expect(page.locator('[data-status-text]')).toHaveText('Source changed — Run or Step will assemble again.');
  await expect(page.locator('.cm-breakpoint-gutter button[aria-label="Breakpoint on line 4"]')).toHaveAttribute('aria-pressed', 'true');
});

test('Ctrl+B toggles the breakpoint on the cursor line', async ({ page }) => {
  await ready(page);
  await setSource(page, ' NOP\n HLT\n END 0\n');
  await page.locator('[data-action="assemble"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Assembled. Ready to run.');
  await page.locator('#editor .cm-line').nth(1).click();
  await page.keyboard.press('Control+b');
  await expect(page.locator('.cm-breakpoint-gutter button[aria-label="Breakpoint on line 2"]')).toHaveAttribute('aria-pressed', 'true');
});
