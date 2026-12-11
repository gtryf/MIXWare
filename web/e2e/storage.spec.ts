import { expect, test, type Page } from '@playwright/test';

async function ready(page: Page, url = '/') {
  await page.goto(url);
  await expect(page.locator('#status')).toHaveAttribute('data-run-status', 'idle', { timeout: 30_000 });
}

const program = (page: Page) => page.locator('[data-program-select]');
const saveState = (page: Page) => page.locator('[data-save-state]');
// The whole text, copied out of the editor as a reader would: CodeMirror draws only the lines in view.
async function lines(page: Page, editor: string): Promise<string> {
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.locator(`${editor} .cm-content`).click();
  await page.keyboard.press('Control+A');
  await page.keyboard.press('Control+C');
  return page.evaluate(() => navigator.clipboard.readText());
}

async function saveCopy(page: Page, name: string) {
  await page.locator('[data-program-save-as]').click();
  await page.locator('[data-name-form] input').fill(name);
  await page.locator('[data-name-form] input').press('Enter');
  await expect(saveState(page)).toHaveText(`Saved in this browser as “${name}”.`);
}

test('an example is kept only once saved, and a saved program comes back after a reload', async ({ page }) => {
  await ready(page);
  await expect(program(page)).toHaveValue('example:primes');
  await expect(page.locator('[data-program-rename]')).toBeDisabled();
  await saveCopy(page, 'mine');
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+Home');
  await page.keyboard.insertText('* kept after a reload\n');
  await expect(saveState(page)).toHaveText('Saved in this browser.');
  await ready(page);
  await expect(program(page)).toHaveValue('saved:mine');
  await expect(page.locator('#editor .cm-line').first()).toHaveText('* kept after a reload');
});

test('rename and delete; delete asks on the page first', async ({ page }) => {
  await ready(page);
  await saveCopy(page, 'first');
  await page.locator('[data-program-rename]').click();
  await page.locator('[data-name-form] input').fill('second');
  await page.locator('[data-name-form] button[type="submit"]').click();
  await expect(saveState(page)).toHaveText('Renamed to “second”.');
  await expect(program(page)).toHaveValue('saved:second');
  await page.locator('[data-program-delete]').click();
  await expect(page.locator('[data-confirm]')).toContainText('Delete “second”?');
  await page.locator('[data-confirm-yes]').click();
  await expect(saveState(page)).toHaveText('Deleted “second”.');
  await expect(program(page)).toHaveValue('example:primes');
  await expect(page.locator('[data-program-select] option[value="saved:second"]')).toHaveCount(0);
});

test('a copied link opens the same program, deck included, as a new program', async ({ page, browser }) => {
  await ready(page);
  await program(page).selectOption('example:perms');
  await saveCopy(page, 'Μετάθεση');
  await page.locator('#editor .cm-content').click();
  await page.keyboard.press('Control+Home');
  await page.keyboard.insertText('* Σχόλιο — ünïcödé\n');
  const source = await lines(page, '#editor');
  const deck = await lines(page, '#deck');
  expect(deck.length).toBeGreaterThan(0);
  await page.locator('[data-share]').click();
  await expect(page.locator('[data-share-note]')).toHaveText(/^(Link copied|Copy the link from the box)\.$/);
  const link = await page.locator('[data-share-result] input').inputValue();
  expect(link).toContain('#p=');

  const other = await (await browser.newContext()).newPage();   // empty storage, as another reader would have
  await ready(other, link);
  await expect(other.locator('[data-program-select]')).toHaveValue('saved:shared');
  await expect(other.locator('[data-save-state]')).toHaveText('Opened the shared program as “shared”.');
  expect(await lines(other, '#editor')).toBe(source);
  expect(await lines(other, '#deck')).toBe(deck);
  expect(new URL(other.url()).hash).toBe('');                    // the fragment is cleared
  await other.locator('[data-action="run"]').click();
  await expect(other.locator('[data-status-text]')).toHaveText('Halted.');
});

test('a link pasted into a tab already open on the page opens too', async ({ page }) => {
  await ready(page);
  await page.locator('[data-share]').click();
  await expect(page.locator('[data-share-note]')).toHaveText(/^(Link copied|Copy the link from the box)\.$/);
  const link = await page.locator('[data-share-result] input').inputValue();
  await page.goto(link);                                            // only the fragment changes: no reload
  await expect(program(page)).toHaveValue('saved:shared');
  expect(new URL(page.url()).hash).toBe('');
});

test('a long link is still made, with a warning that it may be cut', async ({ page }) => {
  await ready(page);
  const filler = Array.from({ length: 1500 }, (_, k) => `L${k} CON ${(k * 7919) % 1000003}`).join('\n');
  await page.locator('#editor .cm-content').click();
  await page.keyboard.insertText(filler + '\n');
  await page.locator('[data-share]').click();
  await expect(page.locator('[data-share-note]')).toContainText('mail and chat apps may cut it');
  expect((await page.locator('[data-share-result] input').inputValue()).length).toBeGreaterThan(8000);
});

test('an edit to the deck makes the run stale, as an edit to the source does', async ({ page }) => {
  await ready(page);
  await program(page).selectOption('example:perms');
  await page.locator('[data-action="step"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Paused at line 8.');
  await expect(page.locator('#editor .cm-pc-line')).toHaveCount(1);
  await page.locator('#deck .cm-content').click();
  await page.keyboard.press('Control+End');
  await page.keyboard.insertText('\n');
  await expect(page.locator('[data-status-text]')).toHaveText('Source changed — Run or Step will assemble again.');
  await expect(page.locator('#editor .cm-pc-line')).toHaveCount(0);
  await expect(page.locator('#editor .cm-count-stale').first()).toBeVisible();
});

test('a card longer than 80 columns is marked past column 80', async ({ page }) => {
  await ready(page);
  await page.locator('#deck .cm-content').click();
  await page.keyboard.insertText('X'.repeat(85));
  await expect(page.locator('#deck .cm-past-card')).toHaveText('XXXXX');
  await expect(page.locator('[data-deck-position]')).toHaveText('card 1, column 86');
});

test('the repository Examples folder opens as a folder, and perms runs with its deck', async ({ page }) => {
  // The browser's own folder picker cannot be driven from a test, so it hands back a folder in the
  // origin-private file system holding the repository's perms.mixal and perms-input.deck.
  const fs = (await import('node:' + 'fs/promises')) as { readFile(path: string, enc: string): Promise<string> };
  const files = {
    'perms.mixal': await fs.readFile('../Examples/perms.mixal', 'utf8'),
    'perms-input.deck': await fs.readFile('../Examples/perms-input.deck', 'utf8'),
  };
  await page.addInitScript(() => {
    (window as unknown as { showDirectoryPicker: () => Promise<FileSystemDirectoryHandle> }).showDirectoryPicker = async () =>
      (await navigator.storage.getDirectory()).getDirectoryHandle('Examples', { create: true });
  });
  await ready(page);
  await page.evaluate(async (files) => {
    const dir = await (await navigator.storage.getDirectory()).getDirectoryHandle('Examples', { create: true });
    for (const [name, text] of Object.entries(files)) {
      const w = await (await dir.getFileHandle(name, { create: true })).createWritable();
      await w.write(text);
      await w.close();
    }
  }, files);
  await page.locator('[data-open-folder]').click();
  await expect(program(page)).toHaveValue('saved:perms');
  await expect(page.locator('[data-storage-label]')).toHaveText('Folder: Examples');
  expect(await lines(page, '#deck')).toBe(files['perms-input.deck'].replace(/\r\n/g, '\n'));   // the editor keeps lines, not line ends
  await page.locator('[data-action="run"]').click();
  await expect(page.locator('[data-status-text]')).toHaveText('Halted.');
  const printed = (await page.locator('#printer .printer-page').last().textContent())!.split('\n').map((l) => l.trimEnd()).filter(Boolean);
  expect(printed[printed.length - 1]).toBe('    (    A    D    G)        (    C    E    B)');

  // An edit to the deck is written as perms.deck beside the repository's file, which is left alone.
  await page.locator('#deck .cm-content').click();
  await page.keyboard.press('Control+End');
  await page.keyboard.insertText('\n');
  await expect(saveState(page)).toHaveText('Saved in the folder Examples.');
  const names = await page.evaluate(async () => {
    const dir = await (await navigator.storage.getDirectory()).getDirectoryHandle('Examples');
    const out: string[] = [];
    for await (const name of (dir as unknown as { keys(): AsyncIterable<string> }).keys()) out.push(name);
    return out.sort();
  });
  expect(names).toEqual(['perms-input.deck', 'perms.deck', 'perms.mixal']);
});
