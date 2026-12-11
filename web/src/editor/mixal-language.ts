// MIXAL highlighting, ported from the CodeMirror 5 mode of the 2018 web UI. Same token
// classes; the source is in the free-form terminal format.
import { StreamLanguage, type StreamParser, type StringStream } from '@codemirror/language';
import { tags } from '@lezer/highlight';

const words = (s: string) => new Set(s.split(' '));

const pseudos = words('orig equ con alf end');
const ops = words(
  'nop add sub mul div num char hlt sla sra slax srax slc src ' +
  'move ' +
  'lda ld1 ld2 ld3 ld4 ld5 ld6 ldx ' +
  'ldan ld1n ld2n ld3n ld4n ld5n ld6n ldxn ' +
  'sta st1 st2 st3 st4 st5 st6 stx stj stz ' +
  'jbus ioc in out jred ' +
  'jmp jsj jov jnov jl je jg jge jne jle ' +
  'jan jaz jap jann janz janp ' +
  'j1n j1z j1p j1nn j1nz j1np ' +
  'j2n j2z j2p j2nn j2nz j2np ' +
  'j3n j3z j3p j3nn j3nz j3np ' +
  'j4n j4z j4p j4nn j4nz j4np ' +
  'j5n j5z j5p j5nn j5nz j5np ' +
  'j6n j6z j6p j6nn j6nz j6np ' +
  'jxn jxz jxp jxnn jxnz jxnp ' +
  'inca deca enta enna ' +
  'inc1 dec1 ent1 enn1 ' +
  'inc2 dec2 ent2 enn2 ' +
  'inc3 dec3 ent3 enn3 ' +
  'inc4 dec4 ent4 enn4 ' +
  'inc5 dec5 ent5 enn5 ' +
  'inc6 dec6 ent6 enn6 ' +
  'incx decx entx ennx ' +
  'cmpa cmp1 cmp2 cmp3 cmp4 cmp5 cmp6 cmpx',
);
const operatorChar = /[+\-*/:,()=]/;
const whiteSpaceChar = /[\t ]/;

type Tokenizer = (stream: StringStream, state: MixalState) => string | null;
export interface MixalState {
  tokenize: Tokenizer;
}

// Every line starts afresh: a comment, or the location field.
const tokenBase: Tokenizer = (stream, state) => {
  if (stream.sol() && stream.peek() === '*') {
    stream.skipToEnd();
    return 'comment';
  }
  state.tokenize = loc;
  return state.tokenize(stream, state);
};

const loc: Tokenizer = (stream, state) => {
  state.tokenize = op;
  if (!stream.eatWhile(/[0-9A-Za-z]/)) return state.tokenize(stream, state);   // no label
  return /\d[Hh]/.test(stream.current()) ? 'localLabel' : 'identifier';
};

const op: Tokenizer = (stream, state) => {
  if (stream.eatSpace()) return null;
  state.tokenize = operand;
  stream.eatWhile(/[^\t ]/);
  const s = stream.current().toLowerCase();
  if (pseudos.has(s)) {
    if (s === 'alf') state.tokenize = alf;
    return 'builtin';
  }
  if (ops.has(s)) return 'keyword';
  return 'invalid';
};

const operand: Tokenizer = (stream, state) => {
  if (stream.eatSpace()) return null;
  state.tokenize = parseOperand;
  return state.tokenize(stream, state);
};

const parseOperand: Tokenizer = (stream, state) => {
  if (stream.match(/^[0-9A-Za-z]+/)) return /^\d+$/.test(stream.current()) ? 'number' : 'identifier';
  if (operatorChar.test(stream.peek() ?? '')) {
    stream.next();
    return 'operator';
  }
  if (whiteSpaceChar.test(stream.peek() ?? '')) {
    state.tokenize = comment;
    return state.tokenize(stream, state);
  }
  stream.next();
  return 'invalid';
};

// ALF takes the five characters after one or two blanks.
const alf: Tokenizer = (stream, state) => {
  state.tokenize = comment;
  if (stream.eat(' ')) {
    stream.eat(' ');
    for (let i = 0; i < 5 && !stream.eol(); i++) stream.next();
    return 'string';
  }
  stream.next();
  return 'invalid';
};

const comment: Tokenizer = (stream) => {
  if (stream.eatSpace()) return null;
  stream.skipToEnd();
  return 'comment';
};

export const mixalParser: StreamParser<MixalState> = {
  name: 'mixal',
  startState: () => ({ tokenize: tokenBase }),
  token(stream, state) {
    if (stream.sol()) state.tokenize = tokenBase;
    return state.tokenize(stream, state);
  },
  tokenTable: {
    comment: tags.lineComment,
    localLabel: tags.definition(tags.labelName),   // 'def' in 2018; renamed, as CodeMirror 6 reserves that name
    identifier: tags.variableName,
    builtin: tags.processingInstruction,
    keyword: tags.keyword,
    number: tags.number,
    operator: tags.operator,
    string: tags.string,
    invalid: tags.invalid,
  },
};

export const mixal = StreamLanguage.define(mixalParser);
