import { expect, test } from '@playwright/test';
import { press, ready, setSource, time } from './helpers';

// The anti-goal: the playground must give the book's answers. Each check names its page in TAOCP Vol. 1.
const collapse = (s: string) => s.trim().replace(/ +/g, ' ');

test('Program P prints the table of p.147, with no blank page above it, in the native time', async ({ page }) => {
  await ready(page);
  await press(page, 'run', 'Halted.');
  const pages = page.locator('#printer .printer-page');
  await expect(pages).toHaveCount(1);                       // IOC 0 at the start makes no blank page
  const lines = (await pages.first().textContent())!.split('\n').filter((l) => l.trim());
  expect(collapse(lines[0])).toBe('FIRST FIVE HUNDRED PRIMES');
  expect(collapse(lines[1])).toBe('0002 0233 0547 0877 1229 1597 1993 2371 2749 3187');
  expect(collapse(lines[lines.length - 1])).toBe('0229 0541 0863 1223 1583 1987 2357 2741 3181 3571');
  expect(lines).toHaveLength(51);
  await expect(time(page)).toHaveText('time: 190,899 u');  // the native engine's time, not a book value
});

test('Program M has the profile of p.145 and the time 5 + 5n + 3A of p.146', async ({ page }) => {
  await ready(page);
  await page.locator('[data-program-select]').selectOption('example:maximum');
  // The example comes with the engine tests' caller: n = 5, X[1..5] = 5,4,3,2,1, so A = 4.
  await press(page, 'run', 'Halted.');

  // The lines assembled at 3000-3009, found by their locations, not their line numbers.
  const cells = await page.locator('.cm-count[data-locations]').evaluateAll((els) =>
    els.map((e) => ({ at: Number((e as HTMLElement).dataset.locations), text: e.textContent ?? '' })));
  const program = cells.filter((c) => c.at >= 3000 && c.at <= 3009).sort((a, b) => a.at - b.at);
  expect(program.map((c) => c.at)).toEqual([3000, 3001, 3002, 3003, 3004, 3005, 3006, 3007, 3008, 3009]);
  const n = 5, A = 4;
  const counts = program.map((c) => Number(c.text.split(' · ')[0]));
  const units = program.map((c) => Number(c.text.split(' · ')[1].replace(/[u,]/g, '')));
  expect(counts).toEqual([1, 1, 1, n - 1, n - 1, A + 1, A + 1, n, n, 1]);
  expect(units.reduce((s, u) => s + u, 0)).toBe(5 + 5 * n + 3 * A);
  await expect(page.locator('#registers tr', { hasText: 'rA' })).toContainText('+5');   // the maximum
});

test('perms with its deck multiplies the permutations of 1.3.3 to (A D G)(C E B)', async ({ page }) => {
  await ready(page);
  await page.locator('[data-program-select]').selectOption('example:perms');
  await press(page, 'run', 'Halted.');
  const printed = (await page.locator('#printer').textContent())!;
  const lines = printed.split('\n').map((l) => l.trimEnd()).filter(Boolean);
  expect(lines[lines.length - 1]).toBe('    (    A    D    G)        (    C    E    B)');
});

test('every example assembles as it opens', async ({ page }) => {
  await ready(page);
  const names = await page.locator('[data-program-select] option[value^="example:"]').evaluateAll((os) => os.map((o) => (o as HTMLOptionElement).value));
  expect(names).toEqual(['example:easter', 'example:maximum', 'example:perms', 'example:primes']);
  for (const name of names) {
    await page.locator('[data-program-select]').selectOption(name);
    await press(page, 'assemble', 'Assembled. Ready to run.');
  }
});

test('a program with no cards left faults at the IN, as p.138 leaves no other choice', async ({ page }) => {
  await ready(page);
  await setSource(page, ' IN 2000(16)\n HLT\n END 0\n');
  await press(page, 'run', 'Fault at line 1: CARD_READER: no more cards.');
});
