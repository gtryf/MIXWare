import { deckNames } from './storage/folder';
import { makeProgram, type StoredProgram } from './storage/program';

// The repository's Examples folder, bundled at build time. Examples are read-only: an edit is kept
// only when saved under a new name.
const sources = import.meta.glob<string>('../../Examples/*.mixal', { query: '?raw', import: 'default', eager: true });
const decks = import.meta.glob<string>('../../Examples/*.deck', { query: '?raw', import: 'default', eager: true });

const base = (path: string) => path.slice(path.lastIndexOf('/') + 1);

/**
 * Callers for examples that the book gives as subroutines, with no END of their own. The repository's
 * files stay as the book prints them; the playground adds the caller so the example runs as it opens.
 */
export const CALLERS: Record<string, string> = {
  // Program M (p.145), with the caller the engine tests use: n = 5 and X[1..5] = 5,4,3,2,1, so the
  // maximum changes at every k (A = 4) and the time is 5 + 5n + 3A = 42u (p.146).
  maximum: [
    '* A caller for Program M: n = 5, X[1..5] = 5, 4, 3, 2, 1.',
    '\tORIG\t1001',
    '\tCON\t5',
    '\tCON\t4',
    '\tCON\t3',
    '\tCON\t2',
    '\tCON\t1',
    '\tORIG\t3500',
    'DRIVE\tENT1\t5',
    '\tJMP\tMAXIMUM',
    '\tHLT',
    '\tEND\tDRIVE',
    '',
  ].join('\n'),
};

export function examplesFrom(
  sourceFiles: Record<string, string>,
  deckFiles: Record<string, string>,
  callers: Record<string, string> = CALLERS,
): StoredProgram[] {
  const deckByFile = new Map(Object.entries(deckFiles).map(([path, text]) => [base(path), text]));
  return Object.entries(sourceFiles)
    .map(([path, source]) => {
      const name = base(path).replace(/\.mixal$/, '');
      const deck = deckNames(name).map((f) => deckByFile.get(f)).find((d) => d !== undefined);
      const caller = callers[name];
      const full = caller ? `${source}${source.endsWith('\n') ? '' : '\n'}${caller}` : source;
      return makeProgram(name, full, deck);
    })
    .sort((a, b) => a.name.localeCompare(b.name));
}

export const EXAMPLES = examplesFrom(sources, decks);
export const DEFAULT_EXAMPLE = 'primes';
