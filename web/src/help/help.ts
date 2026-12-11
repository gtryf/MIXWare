import { GROUPS } from './reference';

// The help page: a guide to the playground in a dialog, with the instruction chart at the end.
// Page numbers are those of TAOCP Vol. 1, 3rd edition.

const SECTIONS = `
<section id="help-start">
  <h3>Start here</h3>
  <ol class="tour">
    <li><strong>Pick a program.</strong> The <em>Program</em> list opens with the examples from the book. <em>primes</em> is Program P (p.148), which prints a table of the first 500 primes.</li>
    <li><strong>Press Run</strong> (<kbd>Ctrl</kbd>+<kbd>Enter</kbd>). The source is assembled, the program runs to its HLT, the table comes out on the line printer, and the status line shows the time it took.</li>
    <li><strong>Look at the counts.</strong> Beside every line of the source is how many times it ran and how many units it cost. That is the profile the book works out by hand for its programs.</li>
    <li><strong>Step through it.</strong> Press Step (<kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>Enter</kbd>) to run one instruction at a time. The line about to run is marked in the source, and PC in memory. Registers that changed are marked in amber.</li>
    <li><strong>Set a breakpoint.</strong> Click in the margin left of a line number, or press <kbd>Ctrl</kbd>+<kbd>B</kbd> on the line, and Run stops before that line runs.</li>
    <li><strong>Make it yours.</strong> Examples are kept as the book prints them; <em>Save a copy</em> to change one. Your own programs are saved as you type.</li>
  </ol>
  <p>Hover over any button, panel title or register for a short note on what it does.</p>
</section>

<section id="help-mixal">
  <h3>Writing MIXAL</h3>
  <p>The editor reads MIXAL in the book's terminal format (p.152): each line has a location, an operation and an address, separated by spaces or tabs; anything after the address is a remark.</p>
  <pre class="help-code">* A line that starts with an asterisk is a comment.
START   LDA   X          rA ← the word at X
        ADD   Y(1:5)     add its bytes 1 to 5
        STA   SUM
        HLT
X       CON   20
Y       CON   22
SUM     CON   0
        END   START      begin at START</pre>
  <ul>
    <li><strong>Location</strong> is an optional symbol: up to ten letters and digits, at least one a letter. <code>0H</code>–<code>9H</code> are local symbols, used as <code>1B</code> (the nearest one back) and <code>1F</code> (the nearest one forward).</li>
    <li><strong>Address</strong> is <code>A,I(F)</code>: an address, an index register 1–6 added to it, and a field. Each part is optional; the field defaults to the operation's own (shown in the chart below). <code>*</code> is the current location, and <code>=value=</code> is a literal constant placed after the program.</li>
    <li><strong>Expressions</strong> use <code>+ - * / //</code> and <code>:</code> (as in <code>1:3</code>, which is 1×8+3), strictly from left to right.</li>
    <li><strong>Pseudo-operations:</strong> <code>EQU</code> names a value, <code>ORIG</code> sets the location, <code>CON</code> places a word, <code>ALF</code> places five characters, and <code>END</code> ends the program and gives the address it starts at.</li>
  </ul>
  <p>Errors are underlined in the editor as soon as you assemble. Hover over one to read it; <kbd>F8</kbd> moves to the next.</p>
</section>

<section id="help-run">
  <h3>Running a program</h3>
  <dl class="help-terms">
    <dt>Assemble</dt><dd>Translates the source and loads it into a fresh machine. Run and Step do this for you whenever the source or the deck changed.</dd>
    <dt>Run</dt><dd>Runs until HLT, a breakpoint, a fault, or until the program waits for a line on the terminal. After HLT or a fault, Run starts the program again.</dd>
    <dt>Step</dt><dd>Runs one instruction.</dd>
    <dt>Run to end</dt><dd>Runs past every breakpoint.</dd>
    <dt>Stop</dt><dd>Stops a running program where it is; Run or Step goes on from there.</dd>
    <dt>Reset</dt><dd>Loads the program into a fresh machine again: registers cleared, devices emptied, time back to 0.</dd>
  </dl>
  <p>The program is placed straight into memory and starts at the address given by <code>END</code>; the playground does not go through the card loader.</p>
  <p><strong>When the machine stops by itself.</strong> Whatever section 1.3.1 leaves undefined stops the machine at that word with a message, instead of guessing: an undefined operation or field, an address or index register outside its range, a jump outside memory, running past location 3999, a negative shift. A device that cannot go on (no more cards, nothing typed) stops it the same way. Floating point (F = 6 on ADD, SUB, MUL, DIV and CMPA) is left to section 4.2 in the book, so it stops the machine too. The reason is in the status line and under Messages.</p>
</section>

<section id="help-machine">
  <h3>The machine</h3>
  <p>The registers are drawn as in Fig. 13 (p.126): a box for the sign, then one for each byte. A byte holds 0 to 63; a word is a sign and five bytes.</p>
  <dl class="help-terms">
    <dt>rA, rX</dt><dd>The accumulator and the extension, five bytes each. MUL, DIV and the shifts that end in X treat them as one ten-byte register.</dd>
    <dt>rI1–rI6</dt><dd>Index registers, two bytes each. An instruction with I = <var>i</var> adds rI<var>i</var> to its address.</dd>
    <dt>rJ</dt><dd>The jump register: every jump that is taken, except JSJ, puts the location after it here, which is how a subroutine returns.</dd>
    <dt>PC</dt><dd>The location of the next instruction.</dd>
    <dt>Overflow</dt><dd>Lit when a result did not fit. JOV and JNOV test it, and leave it off.</dd>
    <dt>Comparison</dt><dd>L, E or G: set by the CMP instructions, tested by JL, JE, JG, JGE, JNE and JLE.</dd>
  </dl>
  <p><strong>Memory</strong> lists the 4000 words with their sign and bytes, their value as a number, and the instruction they would be. The PC row is green, and Follow PC keeps it in view at every stop.</p>
</section>

<section id="help-io">
  <h3>Input and output</h3>
  <table class="help-table">
    <thead><tr><th scope="col">Unit</th><th scope="col">Device</th><th scope="col">Block</th><th scope="col">In the playground</th></tr></thead>
    <tbody>
      <tr><td>0–7</td><td>Magnetic tapes</td><td>100 words</td><td>Empty at the start; <em>Show contents</em> under Other devices shows what was written.</td></tr>
      <tr><td>8–15</td><td>Disks</td><td>100 words</td><td>As tapes, except that IN, OUT and IOC take the block number from rX.</td></tr>
      <tr><td>16</td><td>Card reader</td><td>16 words, 80 characters</td><td>Reads the card deck below the source, one card a line. Past column 80 nothing is read.</td></tr>
      <tr><td>17</td><td>Card punch</td><td>16 words</td><td>Shown under Other devices.</td></tr>
      <tr><td>18</td><td>Line printer</td><td>24 words, 120 characters</td><td>Printed on green-bar paper; <code>IOC 0(18)</code> starts a new page.</td></tr>
      <tr><td>19</td><td>Terminal</td><td>14 words, 70 characters</td><td>OUT types a line; IN waits for you to type one.</td></tr>
      <tr><td>20</td><td>Paper tape</td><td>14 words</td><td>Shown under Other devices.</td></tr>
    </tbody>
  </table>
  <p>Text is in MIX's own character code, in which a byte stands for one character (Table 1, p.140): letters, digits, space and a few signs.</p>
</section>

<section id="help-time">
  <h3>Time</h3>
  <p>Time is counted in units (<em>u</em>) as the book counts it (p.138): each instruction's own time from the chart below, and nothing for waiting on input or output or after HLT. That is why a run in the playground can be checked against the book: Program P takes 190,899 u to print its table.</p>
  <p>The count column shows, for each line, how many times it ran and the units it cost in all. Counts dim when the source changes after a run.</p>
</section>

<section id="help-programs">
  <h3>Programs and sharing</h3>
  <ul>
    <li>Programs are kept in this browser. Your own are saved a moment after you stop typing; the line top right says when.</li>
    <li>The examples are read-only. <em>Save a copy</em> keeps your changes under a new name.</li>
    <li><em>Open folder</em> (Chromium-based browsers) works on a folder of <code>.mixal</code> files on your computer instead, with each program's deck in <code>name.deck</code> beside it.</li>
    <li><em>Copy link</em> puts the whole program and its deck into a link. Whoever opens it gets their own copy; nothing is sent to a server.</li>
  </ul>
</section>

<section id="help-keys">
  <h3>Keyboard</h3>
  <table class="help-table keys">
    <tbody>
      <tr><td><kbd>Ctrl</kbd>+<kbd>Enter</kbd></td><td>Run</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>Enter</kbd></td><td>Step</td></tr>
      <tr><td><kbd>Esc</kbd></td><td>Stop a running program; close this help</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>B</kbd></td><td>Set or remove the breakpoint on the cursor's line</td></tr>
      <tr><td><kbd>Ctrl</kbd>+<kbd>F</kbd></td><td>Find in the source</td></tr>
      <tr><td><kbd>F8</kbd></td><td>Next assembly error</td></tr>
      <tr><td><kbd>?</kbd></td><td>Open this help (outside the editors)</td></tr>
    </tbody>
  </table>
  <p>On a Mac, <kbd>Cmd</kbd> works for <kbd>Ctrl</kbd>.</p>
</section>
`;

function chart(): string {
  const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;');
  const groups = GROUPS.map((g) => `
    <tbody>
      <tr class="group"><th colspan="5" scope="colgroup">${esc(g.title)}</th></tr>
      ${g.ops.map((o) => `<tr><td><code>${o.name}</code></td><td>${o.c}</td><td>${o.f}</td><td>${o.timeText ?? o.time}</td><td>${esc(o.meaning)}</td></tr>`).join('')}
    </tbody>`).join('');
  return `
<section id="help-chart">
  <h3>Instruction chart</h3>
  <p>Every operation as in Table 1 (pp.140–141), with its operation code C, its default field F, its time in units, and what it does. M is the address after indexing; V is the field F of the word at M. A field <code>(L:R)</code> is written in an instruction as 8L + R.</p>
  <input type="search" class="chart-filter" placeholder="Find an operation, e.g. JMP or store" aria-label="Find an operation" data-chart-filter />
  <table class="help-table chart">
    <thead><tr><th scope="col">Op</th><th scope="col">C</th><th scope="col">F</th><th scope="col">Time</th><th scope="col">What it does</th></tr></thead>
    ${groups}
  </table>
</section>`;
}

const NAV: [string, string][] = [
  ['help-start', 'Start here'], ['help-mixal', 'Writing MIXAL'], ['help-run', 'Running a program'],
  ['help-machine', 'The machine'], ['help-io', 'Input and output'], ['help-time', 'Time'],
  ['help-programs', 'Programs and sharing'], ['help-keys', 'Keyboard'], ['help-chart', 'Instruction chart'],
];

/** Builds the help dialog, opens it from the Help button and the ? key. */
export function bindHelp(dialog: HTMLDialogElement, opener: HTMLButtonElement): void {
  const body = dialog.querySelector<HTMLElement>('[data-help-body]')!;
  const nav = dialog.querySelector<HTMLElement>('[data-help-nav]')!;
  body.innerHTML = SECTIONS + chart();
  nav.replaceChildren(...NAV.map(([id, text]) => Object.assign(document.createElement('a'), { href: `#${id}`, textContent: text })));

  // Contents links scroll the guide; they leave the page's address alone (it carries shared programs).
  nav.addEventListener('click', (e) => {
    const a = (e.target as Element).closest('a');
    if (!a) return;
    e.preventDefault();
    body.querySelector(a.getAttribute('href')!)?.scrollIntoView({ block: 'start' });
  });

  const filter = body.querySelector<HTMLInputElement>('[data-chart-filter]')!;
  filter.addEventListener('input', () => {
    const q = filter.value.trim().toLowerCase();
    for (const tbody of body.querySelectorAll<HTMLElement>('table.chart tbody')) {
      let any = false;
      for (const row of tbody.querySelectorAll<HTMLElement>('tr:not(.group)')) {
        const show = q === '' || row.textContent!.toLowerCase().includes(q);
        row.hidden = !show;
        any ||= show;
      }
      tbody.hidden = !any;
    }
  });

  const open = () => {
    if (!dialog.open) dialog.showModal();
  };
  opener.addEventListener('click', open);
  dialog.querySelector('[data-help-close]')!.addEventListener('click', () => dialog.close());
  dialog.addEventListener('click', (e) => e.target === dialog && dialog.close());   // a click on the backdrop
  dialog.addEventListener('close', () => opener.focus());
  document.addEventListener('keydown', (e) => {
    const t = e.target as HTMLElement;
    const typing = t.closest('input, textarea, select, [contenteditable="true"], .cm-editor');
    if (e.key === '?' && !typing && !e.ctrlKey && !e.metaKey && !e.altKey) {
      e.preventDefault();
      open();
    }
  });
}
