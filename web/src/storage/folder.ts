import { makeProgram, deckOf, type StoredProgram } from './program';
import type { ProgramStorage } from './storage';

// A program is name.mixal with its deck beside it. The repository's examples use name-input.deck,
// so that is read when name.deck is absent; a save always writes name.deck.
export const deckNames = (name: string) => [`${name}.deck`, `${name}-input.deck`];

/** The parts of FileSystemDirectoryHandle this uses, so tests can hand in a fake. */
export interface DirectoryLike {
  readonly name: string;
  values(): AsyncIterable<{ kind: string; name: string }>;
  getFileHandle(name: string, options?: { create?: boolean }): Promise<FileLike>;
  removeEntry(name: string): Promise<void>;
}
export interface FileLike {
  getFile(): Promise<{ text(): Promise<string> }>;
  createWritable(): Promise<{ write(data: string): Promise<void>; close(): Promise<void> }>;
}

export const folderSupported = () => typeof (globalThis as { showDirectoryPicker?: unknown }).showDirectoryPicker === 'function';

export class FolderStorage implements ProgramStorage {
  readonly label: string;

  constructor(private readonly dir: DirectoryLike) {
    this.label = `the folder ${dir.name}`;
  }

  private async read(file: string): Promise<string | null> {
    try {
      return await (await (await this.dir.getFileHandle(file)).getFile()).text();
    } catch (e) {
      if (e instanceof DOMException && e.name === 'NotFoundError') return null;
      throw e;
    }
  }

  private async write(file: string, text: string): Promise<void> {
    const writable = await (await this.dir.getFileHandle(file, { create: true })).createWritable();
    await writable.write(text);
    await writable.close();
  }

  private async tryRemove(file: string): Promise<void> {
    try {
      await this.dir.removeEntry(file);
    } catch (e) {
      if (!(e instanceof DOMException && e.name === 'NotFoundError')) throw e;
    }
  }

  async list(): Promise<string[]> {
    const names: string[] = [];
    for await (const entry of this.dir.values()) {
      if (entry.kind === 'file' && entry.name.toLowerCase().endsWith('.mixal')) names.push(entry.name.slice(0, -'.mixal'.length));
    }
    return names.sort((a, b) => a.localeCompare(b));
  }

  async load(name: string): Promise<StoredProgram | null> {
    const source = await this.read(`${name}.mixal`);
    if (source === null) return null;
    for (const deck of deckNames(name)) {
      const text = await this.read(deck);
      if (text !== null) return makeProgram(name, source, text);
    }
    return makeProgram(name, source);
  }

  async save(program: StoredProgram): Promise<void> {
    await this.write(`${program.name}.mixal`, program.source);
    const deck = deckOf(program);
    if (deck) await this.write(`${program.name}.deck`, deck);
    else await this.tryRemove(`${program.name}.deck`);
  }

  async remove(name: string): Promise<void> {
    await this.dir.removeEntry(`${name}.mixal`);
    await this.tryRemove(`${name}.deck`);
  }
}
