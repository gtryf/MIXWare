import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { press, ready, setSource, statusText } from './helpers';

const WCAG_22_AA = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

async function noViolations(page: Page) {
  const result = await new AxeBuilder({ page }).withTags(WCAG_22_AA).analyze();
  expect(result.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
}

for (const scheme of ['light', 'dark'] as const) {
  test(`no WCAG 2.2 AA violations, ${scheme}: idle, waiting for input, after a fault`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme });
    await ready(page);
    await noViolations(page);

    await setSource(page, ' IN 2000(19)\n HLT\n END 0\n');
    await press(page, 'run', 'Waiting for terminal input.');
    await noViolations(page);

    await setSource(page, ' IN 2000(16)\n HLT\n END 0\n');
    await press(page, 'run', 'Fault at line 1: CARD_READER: no more cards.');
    await noViolations(page);
  });
}

test('every control is reached by Tab, in reading order', async ({ page }) => {
  await ready(page);
  await page.locator('[data-action="step"]').click();          // a machine on screen: memory rows and registers
  await expect(statusText(page)).toHaveText('Paused at line 10.');
  // Every visible, enabled control, numbered in document (reading) order. The gutter's breakpoint
  // buttons are left out of the Tab order on purpose: Ctrl+B sets a breakpoint from the keyboard.
  const count = await page.evaluate(() => {
    const controls = [...document.querySelectorAll<HTMLElement>('button, select, input, summary, [tabindex="0"]')]
      .filter((el) => el.tabIndex >= 0 && !el.closest('[hidden]') && !(el as HTMLButtonElement).disabled && el.offsetParent !== null);
    controls.forEach((el, k) => (el.dataset.tabOrder = String(k)));
    return controls.length;
  });
  const expected = Array.from({ length: count }, (_, k) => k);
  await page.locator('body').click({ position: { x: 1, y: 1 } });
  const reached: number[] = [];
  for (let k = 0; k < count + 5; k++) {
    await page.keyboard.press('Tab');
    const at = await page.evaluate(() => Number((document.activeElement as HTMLElement | null)?.dataset.tabOrder ?? -1));
    if (at >= 0 && reached.includes(at)) break;               // round again: every control has had its turn
    if (at >= 0) reached.push(at);
  }
  expect(reached).toEqual(expected);
});

test('the shortcuts: Ctrl+Enter runs, Ctrl+Shift+Enter steps, Escape stops, Ctrl+B sets a breakpoint', async ({ page }) => {
  await ready(page);
  await setSource(page, ' NOP\n NOP\n HLT\n END 0\n');
  await page.keyboard.press('Control+Shift+Enter');
  await expect(statusText(page)).toHaveText('Paused at line 2.');
  await page.keyboard.press('Control+Enter');
  await expect(statusText(page)).toHaveText('Halted.');

  await setSource(page, 'L JMP L\n END L\n');
  await page.locator('[data-action="assemble"]').click();          // breakpoints go only on lines known to hold code
  await expect(statusText(page)).toHaveText('Assembled. Ready to run.');
  await page.locator('#editor .cm-content').focus();
  await page.keyboard.press('Control+Home');
  await page.keyboard.press('Control+b');
  await expect(page.locator('#announce')).toHaveText('Breakpoint set on line 1.');
  await page.keyboard.press('Control+b');
  await expect(page.locator('#announce')).toHaveText('Breakpoint removed from line 1.');
  await page.keyboard.press('Control+Enter');
  await expect(statusText(page)).toHaveText('Running…');
  await page.keyboard.press('Escape');
  await expect(statusText(page)).toHaveText('Stopped at line 1.');
});

test('with reduced motion asked for, nothing animates', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await ready(page);
  await press(page, 'run', 'Halted.');
  const moving = await page.evaluate(() =>
    [...document.querySelectorAll<HTMLElement>('*')]
      .filter((el) => {
        const s = getComputedStyle(el);
        return (s.animationName !== 'none' && parseFloat(s.animationDuration) > 0) || parseFloat(s.transitionDuration) > 0
          || s.scrollBehavior === 'smooth';
      })
      .map((el) => el.className || el.tagName));
  expect(moving).toEqual([]);
});
