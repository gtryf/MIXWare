import { parseProgram, type StoredProgram } from './program';
import type { ProgramStorage } from './storage';

const DB = 'mix-playground';
const STORE = 'programs';

const done = <T>(request: IDBRequest<T>) =>
  new Promise<T>((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });

/** Programs kept in this browser, the default. */
export class IndexedDbStorage implements ProgramStorage {
  readonly label = 'this browser';
  private db: Promise<IDBDatabase>;

  constructor(factory: IDBFactory = indexedDB, name = DB) {
    const open = factory.open(name, 1);
    open.onupgradeneeded = () => open.result.createObjectStore(STORE, { keyPath: 'name' });
    this.db = done(open);
  }

  private async store(mode: IDBTransactionMode): Promise<IDBObjectStore> {
    return (await this.db).transaction(STORE, mode).objectStore(STORE);
  }

  async list(): Promise<string[]> {
    const keys = await done((await this.store('readonly')).getAllKeys());
    return (keys as string[]).sort((a, b) => a.localeCompare(b));
  }

  async load(name: string): Promise<StoredProgram | null> {
    const value: unknown = await done((await this.store('readonly')).get(name));
    return value === undefined ? null : parseProgram(value);
  }

  async save(program: StoredProgram): Promise<void> {
    await done((await this.store('readwrite')).put(program));
  }

  async remove(name: string): Promise<void> {
    await done((await this.store('readwrite')).delete(name));
  }
}
