import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { ready, setSource } from './helpers';

const WCAG_22_AA = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

test('Help opens the guide; Escape closes it and focus goes back to the button', async ({ page }) => {
  await ready(page);
  const help = page.locator('#help');
  await page.locator('[data-help-open]').click();
  await expect(help).toBeVisible();
  await expect(help.locator('#help-start h3')).toHaveText('Start here');
  await page.keyboard.press('Escape');
  await expect(help).toBeHidden();
  await expect(page.locator('[data-help-open]')).toBeFocused();
});

test('? opens the guide, except while typing in the editor', async ({ page }) => {
  await ready(page);
  await setSource(page, '* what?');
  await expect(page.locator('#help')).toBeHidden();
  await page.locator('body').click({ position: { x: 1, y: 1 } });
  await page.keyboard.press('?');
  await expect(page.locator('#help')).toBeVisible();
});

test('the contents scroll the guide and leave the address alone; the chart can be searched', async ({ page }) => {
  await ready(page);
  await page.locator('[data-help-open]').click();
  await page.locator('[data-help-nav] a', { hasText: 'Instruction chart' }).click();
  await expect(page.locator('#help-chart h3')).toBeInViewport();
  expect(new URL(page.url()).hash).toBe('');
  await page.locator('[data-chart-filter]').fill('JMP');
  const rows = page.locator('table.chart tbody tr:not(.group):visible');
  await expect(rows).toHaveCount(1);
  await expect(rows).toContainText('Jump to M');
});

test('a control shows its note on keyboard focus, tied to it by aria-describedby', async ({ page }) => {
  await ready(page);
  await page.locator('[data-action="assemble"]').focus();
  await page.keyboard.press('Tab');                                  // focus by keyboard: the note shows at once
  const focused = page.locator(':focus');
  const hint = page.locator('#hint');
  await expect(hint).toBeVisible();
  await expect(focused).toHaveAttribute('aria-describedby', 'hint');
  await expect(hint).toHaveText((await focused.getAttribute('data-help'))!);
  await page.keyboard.press('Escape');
  await expect(hint).toBeHidden();
});

test('a control shows its note on hover', async ({ page }) => {
  await ready(page);
  await page.locator('[data-action="step"]').hover();
  await expect(page.locator('#hint')).toContainText('Run one instruction');
});

for (const scheme of ['light', 'dark'] as const) {
  test(`the guide has no WCAG 2.2 AA violations, ${scheme}`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await ready(page);
    await page.locator('[data-help-open]').click();
    const result = await new AxeBuilder({ page }).include('#help').withTags(WCAG_22_AA).analyze();
    expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
  });
}
