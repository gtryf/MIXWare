import { deckNames } from './storage/folder';
import { makeProgram, type StoredProgram } from './storage/program';

// The repository's Examples folder, bundled at build time. Examples are read-only: an edit is kept
// only when saved under a new name.
const sources = import.meta.glob<string>('../../Examples/*.mixal', { query: '?raw', import: 'default', eager: true });
const decks = import.meta.glob<string>('../../Examples/*.deck', { query: '?raw', import: 'default', eager: true });

const base = (path: string) => path.slice(path.lastIndexOf('/') + 1);

export function examplesFrom(sourceFiles: Record<string, string>, deckFiles: Record<string, string>): StoredProgram[] {
  const deckByFile = new Map(Object.entries(deckFiles).map(([path, text]) => [base(path), text]));
  return Object.entries(sourceFiles)
    .map(([path, source]) => {
      const name = base(path).replace(/\.mixal$/, '');
      const deck = deckNames(name).map((f) => deckByFile.get(f)).find((d) => d !== undefined);
      return makeProgram(name, source, deck);
    })
    .sort((a, b) => a.name.localeCompare(b.name));
}

export const EXAMPLES = examplesFrom(sources, decks);
export const DEFAULT_EXAMPLE = 'primes';
