import { DEFAULT_EXAMPLE, EXAMPLES } from '../examples';
import { folderSupported, FolderStorage, type DirectoryLike } from '../storage/folder';
import { IndexedDbStorage } from '../storage/indexeddb';
import { CARD_READER, deckOf, makeProgram, type StoredProgram } from '../storage/program';
import { decodeProgram, encodeProgram, LONG_LINK, SHARE_PREFIX, shareFragment } from '../storage/share';
import { checkName, rename, uniqueName, type ProgramStorage } from '../storage/storage';

export const AUTOSAVE_MS = 1000;
const LAST_KEY = 'mix-playground.current';

/** What the page needs from the source and deck editors and the store. */
export interface ProgramHost {
  getSource(): string;
  getDeck(): string;
  /** Shows a program: text, deck and a fresh machine. */
  show(program: StoredProgram): void;
  running(): boolean;
}

type Current = { name: string; saved: true } | { name: string; saved: false };

/**
 * The program list: browser storage by default, a folder on request, the repository's examples
 * (read-only until saved under a new name), share links in and out.
 */
export class Programs {
  private storage: ProgramStorage;
  private readonly browser: ProgramStorage;
  private current: Current = { name: DEFAULT_EXAMPLE, saved: false };
  private names: string[] = [];
  private timer: ReturnType<typeof setTimeout> | null = null;
  private nameAction: ((name: string) => Promise<void>) | null = null;
  private readonly q = <T extends HTMLElement>(sel: string) => this.root.querySelector<T>(sel)!;

  constructor(private readonly root: HTMLElement, private readonly host: ProgramHost, browser: ProgramStorage = new IndexedDbStorage()) {
    this.browser = browser;
    this.storage = browser;
    this.q<HTMLButtonElement>('[data-open-folder]').hidden = !folderSupported();
    this.q<HTMLSelectElement>('[data-program-select]').addEventListener('change', (e) => void this.choose((e.target as HTMLSelectElement).value));
    this.q('[data-program-new]').addEventListener('click', () => this.askName('New program', '', (n) => this.create(n)));
    this.q('[data-program-save-as]').addEventListener('click', () =>
      this.askName('Save a copy as', uniqueName(this.current.name, this.names), (n) => this.saveAs(n)));
    this.q('[data-program-rename]').addEventListener('click', () => this.askName('Rename to', this.current.name, (n) => this.renameTo(n)));
    this.q('[data-program-delete]').addEventListener('click', () => this.askDelete());
    this.q('[data-confirm-yes]').addEventListener('click', () => void this.deleteCurrent());
    this.q('[data-confirm-no]').addEventListener('click', () => this.closeDialogs());
    this.q('[data-share]').addEventListener('click', () => void this.share());
    this.q('[data-open-folder]').addEventListener('click', () => void this.openFolder());
    this.q('[data-use-browser]').addEventListener('click', () => void this.useBrowser());
    const form = this.q<HTMLFormElement>('[data-name-form]');
    form.addEventListener('submit', (e) => {
      e.preventDefault();
      void this.submitName();
    });
    this.q('[data-name-cancel]').addEventListener('click', () => this.closeDialogs());
    form.addEventListener('keydown', (e) => e.key === 'Escape' && this.closeDialogs());
    // A link pasted into a tab already on this page changes only the fragment: no reload.
    window.addEventListener('hashchange', () => shareFragment(location.hash) !== null && !this.host.running() && void this.openShared());
    window.addEventListener('pagehide', () => void this.flush());
    document.addEventListener('visibilitychange', () => document.visibilityState === 'hidden' && void this.flush());
  }

  /** Opens a shared link if there is one, else the last program, else Program P. */
  async start(): Promise<void> {
    if (shareFragment(location.hash) !== null) {
      await this.openShared(true);
      return;
    }
    await this.refresh();
    const last = localStorage.getItem(LAST_KEY);
    await this.open(last && this.names.includes(last) ? { name: last, saved: true } : { name: DEFAULT_EXAMPLE, saved: false });
  }

  /** Saves the program in the link to browser storage as a new program and opens it. */
  private async openShared(atStart = false): Promise<void> {
    const data = shareFragment(location.hash)!;
    history.replaceState(null, '', location.pathname + location.search);
    await this.flush();
    try {
      const shared = await decodeProgram(data);
      this.storage = this.browser;
      const name = uniqueName('shared', await this.browser.list());
      await this.browser.save({ ...shared, name });
      await this.refresh();
      await this.open({ name, saved: true });
      this.say(`Opened the shared program as “${name}”.`);
    } catch (e) {
      if (atStart) {
        await this.refresh();
        await this.open({ name: DEFAULT_EXAMPLE, saved: false });
      }
      this.say(`The shared link could not be opened: ${message(e)}`);
    }
  }

  /** The source or the deck changed. */
  edited(): void {
    if (!this.current.saved) {
      this.say('An example: edits are not kept until you save a copy.');
      return;
    }
    if (this.timer) clearTimeout(this.timer);
    this.say('Edited.');
    this.timer = setTimeout(() => void this.flush(), AUTOSAVE_MS);
  }

  render(): void {
    const running = this.host.running();
    for (const el of this.root.querySelectorAll<HTMLButtonElement | HTMLSelectElement>('button, select')) {
      if (!el.closest('[data-share-result]')) el.disabled = running;
    }
    if (!running) {
      this.q<HTMLButtonElement>('[data-program-rename]').disabled = !this.current.saved;
      this.q<HTMLButtonElement>('[data-program-delete]').disabled = !this.current.saved;
    }
  }

  private async flush(): Promise<void> {
    if (!this.timer) return;
    clearTimeout(this.timer);
    this.timer = null;
    if (!this.current.saved) return;
    const program = this.snapshot(this.current.name);
    try {
      await this.storage.save(program);
      this.say(`Saved in ${this.storage.label}.`);
    } catch (e) {
      this.say(`Not saved: ${message(e)}`);
    }
  }

  private snapshot(name: string): StoredProgram {
    return makeProgram(name, this.host.getSource(), this.host.getDeck());
  }

  private async refresh(): Promise<void> {
    this.names = await this.storage.list();
    const select = this.q<HTMLSelectElement>('[data-program-select]');
    const group = (label: string, options: [string, string][]) => {
      const g = document.createElement('optgroup');
      g.label = label;
      g.append(...options.map(([value, text]) => Object.assign(document.createElement('option'), { value, textContent: text })));
      return g;
    };
    const saved = group(`Saved in ${this.storage.label}`, this.names.map((n) => [`saved:${n}`, n]));
    const examples = group('Examples', EXAMPLES.map((p) => [`example:${p.name}`, p.name]));
    select.replaceChildren(...(this.names.length ? [saved] : []), examples);
    select.value = `${this.current.saved ? 'saved' : 'example'}:${this.current.name}`;
    this.q<HTMLButtonElement>('[data-use-browser]').hidden = this.storage === this.browser;
    this.q('[data-storage-label]').textContent = this.storage === this.browser ? '' : `Folder: ${(this.storage as FolderStorage).label.replace(/^the folder /, '')}`;
  }

  private async open(target: Current): Promise<void> {
    const program = target.saved ? await this.storage.load(target.name) : EXAMPLES.find((p) => p.name === target.name) ?? null;
    if (!program) throw new Error(`There is no program named ${target.name}.`);
    this.current = target;
    if (target.saved && this.storage === this.browser) localStorage.setItem(LAST_KEY, target.name);
    this.host.show(program);
    this.q<HTMLSelectElement>('[data-program-select]').value = `${target.saved ? 'saved' : 'example'}:${target.name}`;
    this.say(target.saved ? `Saved in ${this.storage.label}.` : 'An example: edits are not kept until you save a copy.');
    this.render();
  }

  private async choose(value: string): Promise<void> {
    await this.flush();
    const [kind, ...rest] = value.split(':');
    await this.guarded(() => this.open({ name: rest.join(':'), saved: kind === 'saved' } as Current));
  }

  private async create(name: string): Promise<void> {
    await this.flush();
    await this.storage.save(makeProgram(name, `* ${name}\n         HLT\n         END  0\n`));
    await this.refresh();
    await this.open({ name, saved: true });
  }

  private async saveAs(name: string): Promise<void> {
    await this.flush();
    await this.storage.save(this.snapshot(name));
    this.current = { name, saved: true };
    await this.refresh();
    if (this.storage === this.browser) localStorage.setItem(LAST_KEY, name);
    this.say(`Saved in ${this.storage.label} as “${name}”.`);
    this.render();
  }

  private async renameTo(name: string): Promise<void> {
    await this.flush();
    await rename(this.storage, this.current.name, name);
    this.current = { name, saved: true };
    if (this.storage === this.browser) localStorage.setItem(LAST_KEY, name);
    await this.refresh();
    this.say(`Renamed to “${name}”.`);
  }

  private askDelete(): void {
    this.closeDialogs();
    const box = this.q('[data-confirm]');
    this.q('[data-confirm-name]').textContent = this.storage === this.browser
      ? `“${this.current.name}”` : `${this.current.name}.mixal and its deck from the folder`;
    box.hidden = false;
    this.q<HTMLButtonElement>('[data-confirm-no]').focus();
  }

  private async deleteCurrent(): Promise<void> {
    this.closeDialogs();
    const gone = this.current.name;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    await this.guarded(async () => {
      await this.storage.remove(gone);
      await this.refresh();
      await this.open(this.names.length ? { name: this.names[0], saved: true } : { name: DEFAULT_EXAMPLE, saved: false });
      this.say(`Deleted “${gone}”.`);
    });
  }

  private async share(): Promise<void> {
    const data = await encodeProgram(this.snapshot(this.current.name));
    const link = `${location.origin}${location.pathname}${SHARE_PREFIX}${data}`;
    const box = this.q('[data-share-result]');
    const input = box.querySelector('input')!;
    input.value = link;
    box.hidden = false;
    let copied = false;
    try {
      await navigator.clipboard.writeText(link);
      copied = true;
    } catch {
      input.select();
    }
    const long = link.length > LONG_LINK ? ` It is ${link.length.toLocaleString('en-US')} characters long; mail and chat apps may cut it.` : '';
    this.q('[data-share-note]').textContent = (copied ? 'Link copied.' : 'Copy the link from the box.') + long;
  }

  private async openFolder(): Promise<void> {
    let dir: DirectoryLike;
    try {
      dir = await (globalThis as unknown as { showDirectoryPicker(o: object): Promise<DirectoryLike> }).showDirectoryPicker({ mode: 'readwrite' });
    } catch (e) {
      if (e instanceof DOMException && e.name === 'AbortError') return;
      this.say(`The folder could not be opened: ${message(e)}`);
      return;
    }
    await this.flush();
    this.storage = new FolderStorage(dir);
    await this.guarded(async () => {
      await this.refresh();
      if (this.names.length === 0) {
        this.current = { name: this.current.name, saved: false };
        await this.refresh();
        this.say('The folder has no .mixal files yet. “Save a copy” puts this program there.');
        this.render();
      } else {
        await this.open({ name: this.names.includes(this.current.name) ? this.current.name : this.names[0], saved: true });
      }
    });
  }

  private async useBrowser(): Promise<void> {
    await this.flush();
    this.storage = this.browser;
    await this.refresh();
    const last = localStorage.getItem(LAST_KEY);
    await this.open(last && this.names.includes(last) ? { name: last, saved: true } : { name: DEFAULT_EXAMPLE, saved: false });
  }

  private askName(title: string, value: string, action: (name: string) => Promise<void>): void {
    this.closeDialogs();
    const form = this.q<HTMLFormElement>('[data-name-form]');
    this.q('[data-name-title]').textContent = title;
    const input = form.querySelector('input')!;
    input.value = value;
    this.q('[data-name-error]').textContent = '';
    this.nameAction = action;
    form.hidden = false;
    input.focus();
    input.select();
  }

  private async submitName(): Promise<void> {
    const name = this.q<HTMLFormElement>('[data-name-form]').querySelector('input')!.value.trim();
    const problem = checkName(name) ?? (this.names.includes(name) ? `There is already a program named ${name}.` : null);
    if (problem) {
      this.q('[data-name-error]').textContent = problem;
      return;
    }
    const action = this.nameAction!;
    this.closeDialogs();
    await this.guarded(() => action(name));
  }

  private closeDialogs(): void {
    this.q('[data-name-form]').hidden = true;
    this.q('[data-confirm]').hidden = true;
    this.nameAction = null;
  }

  private async guarded(work: () => Promise<void>): Promise<void> {
    try {
      await work();
    } catch (e) {
      this.say(message(e));
    }
  }

  private say(text: string): void {
    this.q('[data-save-state]').textContent = text;
  }
}

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));
export const deckInputs = (p: StoredProgram) => (deckOf(p) ? { [Number(CARD_READER)]: deckOf(p) } : {});
