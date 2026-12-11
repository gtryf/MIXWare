import { StringStream } from '@codemirror/language';
import { describe, expect, it } from 'vitest';
import { mixalParser } from './mixal-language';

// The tokens of one line, as [text, style], blanks left out.
function tokens(line: string): [string, string | null][] {
  const state = mixalParser.startState!(2);
  const stream = new StringStream(line, 2, 2);
  const out: [string, string | null][] = [];
  while (!stream.eol()) {
    const style = mixalParser.token(stream, state);
    if (stream.current().trim()) out.push([stream.current(), style]);
    stream.start = stream.pos;
  }
  return out;
}

describe('the MIXAL mode', () => {
  it('reads a label, an operation, an address with a literal and a remark', () => {
    expect(tokens('START LDA =1-L= load it')).toEqual([
      ['START', 'identifier'], ['LDA', 'keyword'], ['=', 'operator'], ['1', 'number'], ['-', 'operator'],
      ['L', 'identifier'], ['=', 'operator'], ['load it', 'comment'],
    ]);
  });

  it('reads an index and a field', () => {
    expect(tokens(' STA PRIME,1(1:3)')).toEqual([
      ['STA', 'keyword'], ['PRIME', 'identifier'], [',', 'operator'], ['1', 'number'], ['(', 'operator'],
      ['1', 'number'], [':', 'operator'], ['3', 'number'], [')', 'operator'],
    ]);
  });

  it('reads a comment line, a local label, a pseudo-operation and an unknown operation', () => {
    expect(tokens('* Program P')).toEqual([['* Program P', 'comment']]);
    expect(tokens('2H INC1 1')[0]).toEqual(['2H', 'localLabel']);
    expect(tokens('L EQU 500')[1]).toEqual(['EQU', 'builtin']);
    expect(tokens(' FOO 1')[0]).toEqual(['FOO', 'invalid']);
  });

  it('reads the blanks and five characters after ALF as a string, as the 2018 mode did', () => {
    expect(tokens(' ALF  FIRST')).toEqual([['ALF', 'builtin'], ['  FIRST', 'string']]);
  });
});
