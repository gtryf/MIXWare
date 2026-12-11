import { expect, type Page } from '@playwright/test';

export async function ready(page: Page, url = '/') {
  await page.goto(url);
  await expect(page.locator('#status')).toHaveAttribute('data-run-status', 'idle', { timeout: 30_000 });
}

export async function setSource(page: Page, text: string) {
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+A');
  await page.keyboard.press('Delete');
  await page.keyboard.insertText(text);
}

export const statusText = (page: Page) => page.locator('[data-status-text]');
export const time = (page: Page) => page.locator('[data-time-value]');

export async function press(page: Page, action: string, status: string) {
  await page.locator(`[data-action="${action}"]`).click();
  await expect(statusText(page)).toHaveText(status, { timeout: 30_000 });
}

/**
 * The whole text of an editor. CodeMirror draws only the lines in view, so the page is made tall
 * enough to draw them all first; this works the same in every browser.
 */
export async function editorText(page: Page, editor: '#editor' | '#deck'): Promise<string> {
  const size = page.viewportSize();
  await page.setViewportSize({ width: size?.width ?? 1280, height: 6000 });
  await page.locator(`${editor} .cm-content`).evaluate((el) => el.closest('.cm-scroller')!.scrollTo(0, 0));
  await page.waitForTimeout(100);
  const text = await page.locator(`${editor} .cm-line`).evaluateAll((els) => els.map((e) => e.textContent ?? '').join('\n'));
  if (size) await page.setViewportSize(size);
  return text;
}
