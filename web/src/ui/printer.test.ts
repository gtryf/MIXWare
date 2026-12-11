import { describe, expect, it } from 'vitest';
import { splitPages } from './printer';
import { clampTerminalLine } from './terminal';

describe('printer pages', () => {
  it('starts a new page at each form feed', () => {
    expect(splitPages('A\nB\n\fC\n')).toEqual([['A', 'B'], ['C']]);
  });

  it('draws no blank page for a form feed with nothing printed before it', () => {
    expect(splitPages('\fTITLE\n')).toEqual([['TITLE']]);
    expect(splitPages('A\n\f\fB\n')).toEqual([['A'], ['B']]);
  });

  it('keeps blank lines inside a page and reads Windows line ends', () => {
    expect(splitPages('A\r\n\r\nB\r\n')).toEqual([['A', '', 'B']]);
  });
});

describe('terminal input', () => {
  it('keeps at most 70 characters', () => {
    expect(clampTerminalLine('X'.repeat(80))).toHaveLength(70);
    expect(clampTerminalLine('AB')).toBe('AB');
  });
});
