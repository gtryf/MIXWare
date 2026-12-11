import type { StoredProgram } from './program';

export interface ProgramStorage {
  /** Where the programs live, for the page to say so. */
  readonly label: string;
  list(): Promise<string[]>;
  load(name: string): Promise<StoredProgram | null>;
  save(program: StoredProgram): Promise<void>;
  remove(name: string): Promise<void>;
}

/** `base`, or `base 2`, `base 3`, … whichever is free. */
export function uniqueName(base: string, taken: Iterable<string>): string {
  const names = new Set(taken);
  if (!names.has(base)) return base;
  for (let k = 2; ; k++) if (!names.has(`${base} ${k}`)) return `${base} ${k}`;
}

/** A name that works as a file name too. */
export function checkName(name: string): string | null {
  const n = name.trim();
  if (!n) return 'A program needs a name.';
  if (/[\\/:*?"<>|]/.test(n)) return 'A name cannot contain \\ / : * ? " < > |';
  if (n.length > 80) return 'A name can be at most 80 characters.';
  return null;
}

export async function rename(storage: ProgramStorage, from: string, to: string): Promise<void> {
  const program = await storage.load(from);
  if (!program) throw new Error(`There is no program named ${from}.`);
  if ((await storage.list()).includes(to)) throw new Error(`There is already a program named ${to}.`);
  await storage.save({ ...program, name: to });
  await storage.remove(from);
}
