import 'fake-indexeddb/auto';
import { IDBFactory } from 'fake-indexeddb';
import { describe, expect, it } from 'vitest';
import { examplesFrom } from '../examples';
import { FolderStorage, type DirectoryLike, type FileLike } from './folder';
import { IndexedDbStorage } from './indexeddb';
import { makeProgram, parseProgram, ProgramFormatError } from './program';
import { decodeProgram, encodeProgram } from './share';
import { rename, uniqueName } from './storage';

class FakeDirectory implements DirectoryLike {
  constructor(readonly files: Map<string, string>, readonly name = 'Examples') {}
  async *values() {
    for (const name of this.files.keys()) yield { kind: 'file', name };
  }
  async getFileHandle(name: string, options?: { create?: boolean }): Promise<FileLike> {
    if (!this.files.has(name) && !options?.create) throw new DOMException('missing', 'NotFoundError');
    return {
      getFile: async () => ({ text: async () => this.files.get(name) ?? '' }),
      createWritable: async () => {
        let text = '';
        return { write: async (d: string) => void (text += d), close: async () => void this.files.set(name, text) };
      },
    };
  }
  async removeEntry(name: string) {
    if (!this.files.delete(name)) throw new DOMException('missing', 'NotFoundError');
  }
}

describe('the program format', () => {
  it('refuses a version it does not know, and says which', () => {
    expect(() => parseProgram({ version: 2, name: 'x', source: '', inputs: {} })).toThrow(ProgramFormatError);
    expect(() => parseProgram({ version: 2, name: 'x', source: '' })).toThrow(/version 2/);
  });

  it('refuses inputs that are not text keyed by unit', () => {
    expect(() => parseProgram({ version: 1, name: 'x', source: '', inputs: { card: 'A' } })).toThrow(ProgramFormatError);
  });
});

describe('share links', () => {
  it('carry a program with text outside ASCII there and back', async () => {
    const program = makeProgram('Δοκιμή ★', '* Σχόλιο — ünïcödé\n HLT\n END 0\n', 'CARD 1\n');
    const data = await encodeProgram(program);
    expect(data).toMatch(/^[A-Za-z0-9_-]+$/);           // safe in a URL fragment as it is
    expect(await decodeProgram(data)).toEqual(program);
  });

  it('say a cut link is cut rather than load half a program', async () => {
    const data = await encodeProgram(makeProgram('p', ' HLT\n'.repeat(200)));
    await expect(decodeProgram(data.slice(0, data.length / 2))).rejects.toThrow(/cut short/);
  });
});

describe('a folder', () => {
  it('reads name-input.deck when there is no name.deck, and writes name.deck', async () => {
    const dir = new FakeDirectory(new Map([['perms.mixal', 'SRC'], ['perms-input.deck', 'DECK'], ['notes.txt', '']]));
    const storage = new FolderStorage(dir);
    expect(await storage.list()).toEqual(['perms']);
    const program = await storage.load('perms');
    expect(program).toEqual(makeProgram('perms', 'SRC', 'DECK'));
    await storage.save({ ...program!, inputs: { 16: 'NEW' } });
    expect(dir.files.get('perms.deck')).toBe('NEW');
    expect(dir.files.get('perms-input.deck')).toBe('DECK');   // the repository's file is left as it is
    expect((await storage.load('perms'))!.inputs['16']).toBe('NEW');
  });

  it('removes name.deck when the deck is emptied', async () => {
    const dir = new FakeDirectory(new Map([['a.mixal', 'S'], ['a.deck', 'D']]));
    await new FolderStorage(dir).save(makeProgram('a', 'S'));
    expect(dir.files.has('a.deck')).toBe(false);
  });
});

describe('browser storage', () => {
  it('keeps, lists, renames and removes programs', async () => {
    const storage = new IndexedDbStorage(new IDBFactory());
    await storage.save(makeProgram('b', 'B'));
    await storage.save(makeProgram('a', 'A', 'D'));
    expect(await storage.list()).toEqual(['a', 'b']);
    expect(await storage.load('a')).toEqual(makeProgram('a', 'A', 'D'));
    await rename(storage, 'a', 'c');
    expect(await storage.list()).toEqual(['b', 'c']);
    await expect(rename(storage, 'b', 'c')).rejects.toThrow(/already/);
    await storage.remove('b');
    expect(await storage.list()).toEqual(['c']);
    expect(await storage.load('b')).toBeNull();
  });

  it('names a second shared program "shared 2"', () => {
    expect(uniqueName('shared', [])).toBe('shared');
    expect(uniqueName('shared', ['shared', 'shared 2'])).toBe('shared 3');
  });
});

describe('the examples', () => {
  it('pair perms.mixal with perms-input.deck', () => {
    const examples = examplesFrom({ '../../Examples/perms.mixal': 'S', '../../Examples/primes.mixal': 'P' }, { '../../Examples/perms-input.deck': 'D' }, {});
    expect(examples).toEqual([makeProgram('perms', 'S', 'D'), makeProgram('primes', 'P')]);
  });

  it('give a subroutine its caller after the book\'s text, which stays as it is', () => {
    const [m] = examplesFrom({ '../../Examples/maximum.mixal': 'EXIT JMP *' }, {}, { maximum: ' HLT\n END 0\n' });
    expect(m.source).toBe('EXIT JMP *\n HLT\n END 0\n');
  });
});
