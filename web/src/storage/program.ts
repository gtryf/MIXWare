// A stored program, the same in browser storage, share links and (as two files) folders.
// Inputs are keyed by unit so paper tape (20) or terminal lines can be added without breaking old programs.
export const PROGRAM_VERSION = 1;
export const CARD_READER = '16';

export interface StoredProgram {
  version: 1;
  name: string;
  source: string;
  inputs: Record<string, string>;
}

export class ProgramFormatError extends Error {}

export const deckOf = (p: StoredProgram) => p.inputs[CARD_READER] ?? '';

export function makeProgram(name: string, source: string, deck = ''): StoredProgram {
  return { version: 1, name, source, inputs: deck ? { [CARD_READER]: deck } : {} };
}

/** Checks a program read from anywhere outside this page; never guesses at what it meant. */
export function parseProgram(value: unknown): StoredProgram {
  if (typeof value !== 'object' || value === null) throw new ProgramFormatError('This is not a MIX program.');
  const v = value as Record<string, unknown>;
  if (v.version !== PROGRAM_VERSION) {
    throw new ProgramFormatError(`This program was saved in format version ${String(v.version)}; this page reads version ${PROGRAM_VERSION} only.`);
  }
  if (typeof v.name !== 'string' || typeof v.source !== 'string') throw new ProgramFormatError('This program has no name or no source.');
  const inputs: Record<string, string> = {};
  if (v.inputs !== undefined) {
    if (typeof v.inputs !== 'object' || v.inputs === null) throw new ProgramFormatError('The program\'s inputs are not readable.');
    for (const [unit, text] of Object.entries(v.inputs)) {
      if (!/^\d+$/.test(unit) || typeof text !== 'string') throw new ProgramFormatError(`The program's input for unit ${unit} is not readable.`);
      inputs[unit] = text;
    }
  }
  return { version: 1, name: v.name, source: v.source, inputs };
}
