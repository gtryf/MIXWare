import { parseProgram, type StoredProgram } from './program';

// A share link carries the whole program in the URL fragment, which browsers never send to a server.
export const SHARE_PREFIX = '#p=';
/** Past this, mail and chat apps may cut the link. */
export const LONG_LINK = 8000;

const toBase64Url = (bytes: Uint8Array) => {
  let binary = '';
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
};

const fromBase64Url = (text: string) => {
  const binary = atob(text.replace(/-/g, '+').replace(/_/g, '/'));
  return Uint8Array.from(binary, (c) => c.charCodeAt(0));
};

async function pipe(bytes: Uint8Array, stream: CompressionStream | DecompressionStream): Promise<Uint8Array> {
  const out = new Blob([bytes as BlobPart]).stream().pipeThrough(stream);
  return new Uint8Array(await new Response(out).arrayBuffer());
}

export async function encodeProgram(program: StoredProgram): Promise<string> {
  const json = new TextEncoder().encode(JSON.stringify(program));
  return toBase64Url(await pipe(json, new CompressionStream('deflate-raw')));
}

export async function decodeProgram(data: string): Promise<StoredProgram> {
  let json: string;
  try {
    json = new TextDecoder('utf-8', { fatal: true }).decode(await pipe(fromBase64Url(data), new DecompressionStream('deflate-raw')));
  } catch {
    throw new Error('This link does not hold a readable program; it may have been cut short.');
  }
  return parseProgram(JSON.parse(json));
}

export const shareFragment = (hash: string) => (hash.startsWith(SHARE_PREFIX) ? hash.slice(SHARE_PREFIX.length) : null);
