// The instruction chart for the help page: every operation the engine knows, with its C and
// default F, its time and what it does. reference.test.ts checks names, codes, fields and times
// against the engine's own table, so the two cannot drift apart.

export interface Op {
  name: string;
  c: number;
  f: number;
  /** Units, as the engine's table has them. */
  time: number;
  /** The time as shown, where the table's number is not the whole story. */
  timeText?: string;
  meaning: string;
}

export interface OpGroup {
  title: string;
  ops: Op[];
}

const REGS = ['A', '1', '2', '3', '4', '5', '6', 'X'];
const regName = (r: string) => (r === 'A' ? 'rA' : r === 'X' ? 'rX' : `rI${r}`);
const op = (name: string, c: number, f: number, time: number, meaning: string, timeText?: string): Op =>
  ({ name, c, f, time, meaning, ...(timeText ? { timeText } : {}) });

const JUMP_CONDITIONS: [string, string][] = [
  ['N', 'is negative'], ['Z', 'is zero'], ['P', 'is positive'],
  ['NN', 'is not negative'], ['NZ', 'is not zero'], ['NP', 'is not positive'],
];

export const GROUPS: OpGroup[] = [
  {
    title: 'Arithmetic',
    ops: [
      op('ADD', 1, 5, 2, 'rA ← rA + V, where V is the field of the word at M. Overflow is set if the sum does not fit.'),
      op('SUB', 2, 5, 2, 'rA ← rA − V.'),
      op('MUL', 3, 5, 10, 'rAX ← rA × V: the ten-byte product goes into rA (high) and rX (low).'),
      op('DIV', 4, 5, 12, 'rA ← rAX ÷ V, rX ← the remainder.'),
    ],
  },
  {
    title: 'Conversion and halt (C = 5)',
    ops: [
      op('NUM', 5, 0, 10, 'rA ← the number whose decimal digits are the character codes in rAX.'),
      op('CHAR', 5, 1, 10, 'rAX ← the character codes of the decimal digits of rA.'),
      op('HLT', 5, 2, 1, 'Stop the machine. Run or Step after it starts the program again.'),
    ],
  },
  {
    title: 'Shifts (C = 6), M places',
    ops: [
      op('SLA', 6, 0, 2, 'Shift rA left by M bytes; zeros come in on the right. Signs do not move.'),
      op('SRA', 6, 1, 2, 'Shift rA right by M bytes.'),
      op('SLAX', 6, 2, 2, 'Shift rAX, as one ten-byte register, left.'),
      op('SRAX', 6, 3, 2, 'Shift rAX right.'),
      op('SLC', 6, 4, 2, 'Rotate rAX left: bytes leaving one end come back at the other.'),
      op('SRC', 6, 5, 2, 'Rotate rAX right.'),
    ],
  },
  {
    title: 'Move',
    ops: [op('MOVE', 7, 1, 1, 'Copy F words, starting at M, to the words starting at the location in rI1; rI1 goes up by F.', '1 + 2F')],
  },
  {
    title: 'Loads',
    ops: [
      ...REGS.map((r, k) => op(`LD${r}`, 8 + k, 5, 2, `${regName(r)} ← the field F of the word at M.`)),
      ...REGS.map((r, k) => op(`LD${r}N`, 16 + k, 5, 2, `${regName(r)} ← the field, with its sign reversed.`)),
    ],
  },
  {
    title: 'Stores',
    ops: [
      ...REGS.map((r, k) => op(`ST${r}`, 24 + k, 5, 2, `Store ${regName(r)} in the field F of the word at M; the rest of the word is kept.`)),
      op('STJ', 32, 2, 2, 'Store rJ in the field (default 0:2): how a subroutine saves its return address.'),
      op('STZ', 33, 5, 2, 'Store zero in the field.'),
    ],
  },
  {
    title: 'Input and output, unit F',
    ops: [
      op('JBUS', 34, 0, 1, 'Jump to M if the unit is busy. Devices here finish each transfer at once, so a unit is never busy.'),
      op('IOC', 35, 0, 1, 'Control the unit: rewind or skip on a tape, position a disk, start a new page on the printer (M = 0).'),
      op('IN', 36, 0, 1, 'Read one block from the unit into memory, starting at M.'),
      op('OUT', 37, 0, 1, 'Write one block to the unit from memory, starting at M.'),
      op('JRED', 38, 0, 1, 'Jump to M if the unit is ready, as every unit that exists is here.'),
    ],
  },
  {
    title: 'Jumps (C = 39)',
    ops: [
      op('JMP', 39, 0, 1, 'Jump to M. rJ ← the location after this instruction.'),
      op('JSJ', 39, 1, 1, 'Jump to M, leaving rJ as it was.'),
      op('JOV', 39, 2, 1, 'Jump if overflow is on; overflow is turned off.'),
      op('JNOV', 39, 3, 1, 'Jump if overflow is off; it is off afterwards either way.'),
      op('JL', 39, 4, 1, 'Jump if the comparison indicator is LESS.'),
      op('JE', 39, 5, 1, 'Jump if EQUAL.'),
      op('JG', 39, 6, 1, 'Jump if GREATER.'),
      op('JGE', 39, 7, 1, 'Jump if GREATER or EQUAL.'),
      op('JNE', 39, 8, 1, 'Jump if not EQUAL.'),
      op('JLE', 39, 9, 1, 'Jump if LESS or EQUAL.'),
    ],
  },
  {
    title: 'Register jumps (C = 40–47)',
    ops: REGS.flatMap((r, k) =>
      JUMP_CONDITIONS.map(([cond, words], f) => op(`J${r}${cond}`, 40 + k, f, 1, `Jump to M if ${regName(r)} ${words}.`))),
  },
  {
    title: 'Address transfers (C = 48–55)',
    ops: REGS.flatMap((r, k) => [
      op(`INC${r}`, 48 + k, 0, 1, `${regName(r)} ← ${regName(r)} + M.`),
      op(`DEC${r}`, 48 + k, 1, 1, `${regName(r)} ← ${regName(r)} − M.`),
      op(`ENT${r}`, 48 + k, 2, 1, `${regName(r)} ← M.`),
      op(`ENN${r}`, 48 + k, 3, 1, `${regName(r)} ← −M.`),
    ]),
  },
  {
    title: 'Comparisons',
    ops: [
      ...REGS.map((r, k) => op(`CMP${r}`, 56 + k, 5, 2, `Compare the field F of ${regName(r)} with the same field of the word at M; set the comparison indicator.`)),
    ],
  },
  {
    title: 'Do nothing',
    ops: [op('NOP', 0, 0, 1, 'No operation.')],
  },
];

export const ALL_OPS: Op[] = GROUPS.flatMap((g) => g.ops);
