using System;
using System.Linq;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>The MIX computer as described in TAOCP Vol. 1, section 1.3.1.</summary>
    public class MachineTests
    {
        static MIXWord StoreA(string field)
        {
            var m = Run(" STA 2000(" + field + ")", x =>
            {
                x.Memory[2000] = Word(-1, 1, 2, 3, 4, 5);
                Copy(Word(1, 6, 7, 8, 9, 0), x.A);
            });
            return m.Memory[2000];
        }

        // The STA examples of section 1.3.1: rA = + 6 7 8 9 0, location 2000 = - 1 2 3 4 5.
        [Theory]
        [InlineData("0:5", 1, 6, 7, 8, 9, 0)]
        [InlineData("1:5", -1, 6, 7, 8, 9, 0)]
        [InlineData("5:5", -1, 1, 2, 3, 4, 0)]
        [InlineData("2:2", -1, 1, 0, 3, 4, 5)]
        [InlineData("2:3", -1, 1, 9, 0, 4, 5)]
        [InlineData("0:1", 1, 0, 2, 3, 4, 5)]
        public void StoreTakesTheRightmostBytesOfTheRegister(string field, int sign, int b1, int b2, int b3, int b4, int b5) =>
            Assert.Equal(Word(sign, b1, b2, b3, b4, b5).ToString(), StoreA(field).ToString());

        [Fact]
        public void LoadingOnlyTheSignGivesASignedZero() =>
            Assert.Equal(MinusZero, Run(" LDA 2000(0:0)", m => m.Memory[2000] = Number(-1, 80)).A.ToString());

        [Fact]
        public void LoadingMinusZeroKeepsTheSign() =>
            Assert.Equal(MinusZero, Run(" LDA 2000", m => m.Memory[2000] = Number(-1, 0)).A.ToString());

        [Fact]
        public void LoadNegativeOfPlusZeroGivesMinusZero() =>
            Assert.Equal(MinusZero, Run(" LDAN 2000").A.ToString());

        [Fact]
        public void LoadIndexNegativeOfPlusZeroGivesMinusZero() =>
            Assert.Equal(MinusZero, Run(" LD1N 2000").I[0].ToString());

        [Fact]
        public void AddingToZeroKeepsTheSignOfRegisterA() =>
            Assert.Equal(MinusZero, Run(" ADD 2000", m => { m.A.Value = -5; m.Memory[2000] = new MIXWord(5); }).A.ToString());

        [Fact]
        public void SubtractingToZeroKeepsTheSignOfRegisterA() =>
            Assert.Equal(MinusZero, Run(" SUB 2000", m => { m.A.Value = -5; m.Memory[2000] = new MIXWord(-5); }).A.ToString());

        [Fact]
        public void AddOverflowWrapsAndSetsTheToggle()
        {
            var m = Run(" ADD 2000", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); });
            Assert.Equal(1, m.A.Value);
            Assert.True(m.Overflow);
        }

        // MUL example of section 1.3.1: (1 1 1 1 1) squared.
        [Fact]
        public void MultiplyGivesATenByteProduct()
        {
            var m = Run(" MUL 2000", x =>
            {
                x.Memory[2000] = Word(1, 1, 1, 1, 1, 1);
                Copy(Word(1, 1, 1, 1, 1, 1), x.A);
            });
            Assert.Equal(Word(1, 0, 1, 2, 3, 4).ToString(), m.A.ToString());
            Assert.Equal(Word(1, 5, 4, 3, 2, 1).ToString(), m.X.ToString());
        }

        [Fact]
        public void MultiplyingMinusOneByZeroGivesMinusZero()
        {
            var m = Run(" MUL 2000", x => x.A.Value = -1);
            Assert.Equal(MinusZero, m.A.ToString());
            Assert.Equal(MinusZero, m.X.ToString());
        }

        [Theory]
        [InlineData(1, 17, 5, 2)]
        [InlineData(-1, 17, -5, -2)]
        public void DivideGivesQuotientAndRemainder(int signA, int x, int quotient, int remainder)
        {
            var m = Run(" DIV 2000", s => { s.A.Sign = signA < 0 ? Sign.Negative : Sign.Positive; s.X.Value = x; s.Memory[2000] = new MIXWord(3); });
            Assert.Equal(quotient, m.A.Value);
            Assert.Equal(remainder, m.X.Value);
        }

        [Fact]
        public void TheQuotientTakesTheSignOfTheTenByteDividend()
        {
            var m = Run(" DIV 2000", x => { x.A.Value = -1; x.X.Value = 17; x.Memory[2000] = new MIXWord(3); });
            Assert.Equal((int)-(((1L << 30) + 17) / 3), m.A.Value);
        }

        [Fact]
        public void EnterMinusZero() => Assert.Equal(MinusZero, Run(" ENTA -0").A.ToString());

        [Fact]
        public void EnterNegativeOfZeroGivesMinusZero() => Assert.Equal(MinusZero, Run(" ENNA 0").A.ToString());

        [Fact]
        public void EnterNegativeIndexOfZeroGivesMinusZero() => Assert.Equal(MinusZero, Run(" ENN3 0").I[2].ToString());

        [Fact]
        public void EnterUsesTheSignOfTheIndexedSum() =>
            Assert.Equal(PlusZero, Run(" ENTA 0,1", m => m.I[0].Sign = Sign.Negative).A.ToString());

        [Fact]
        public void EnterIndexTwoSetsOnlyRegisterI2()
        {
            var m = Run(" ENT2 -0");
            Assert.Equal("-", SignOf(m.I[1]));
            Assert.Equal("+", SignOf(m.I[0]));
        }

        [Fact]
        public void EnterIndexTwoLeavesTheSignOfI1Alone() =>
            Assert.Equal("-", SignOf(Run(" ENT2 0", m => m.I[0].Sign = Sign.Negative).I[0]));

        [Fact]
        public void EnterMinusZeroFromARawInstructionWord()
        {
            var m = new MIXMachine();
            Execute(m, 48, 0, 2, -1);
            Assert.Equal(MinusZero, m.A.ToString());
        }

        [Fact]
        public void IncreaseToZeroKeepsTheSign() =>
            Assert.Equal(MinusZero, Run(" INCA 5", m => m.A.Value = -5).A.ToString());

        [Fact]
        public void DecreaseIndexToZeroKeepsTheSign() =>
            Assert.Equal(MinusZero, Run(" DEC2 -5", m => m.I[1].Value = -5).I[1].ToString());

        [Fact]
        public void JumpOnNoOverflowTurnsTheToggleOff() =>
            Assert.False(Run(" ADD 2000\n JNOV 3000", m => { m.A.Value = MIXWord.MaxValue; m.Memory[2000] = new MIXWord(2); }, 2).Overflow);

        [Fact]
        public void JumpOnOverflowTurnsTheToggleOff()
        {
            var m = Run(" ADD 2000\n JOV 3000", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); }, 2);
            Assert.False(m.Overflow);
            Assert.Equal(3000, m.PC);
        }

        // rJ changes whenever a jump occurs, except on JSJ, and never on a jump not taken.
        [Fact]
        public void AJumpSetsRegisterJ()
        {
            var m = Run(" ADD 2000\n JOV 3000", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); }, 2);
            Assert.Equal(2, m.J.Value);
        }

        [Fact]
        public void JumpSaveJLeavesRegisterJAlone() =>
            Assert.Equal(0, Run(" JSJ 3000").J.Value);

        [Fact]
        public void AJumpNotTakenLeavesRegisterJAlone() =>
            Assert.Equal(0, Run(" JOV 3000").J.Value);

        // Bytes 1, 2 and 3 of an index register count as zero in a comparison.
        [Fact]
        public void CompareIndexCannotBeGreaterOnBytesOneAndTwo() =>
            Assert.Equal(Comparison.LESS, Run(" CMP1 2000(1:2)", m => { m.I[0].Value = 4000; m.Memory[2000] = Word(1, 1, 2, 3, 4, 5); }).CI);

        // The overlapping MOVE example: with rI1 = 1001 the same word is copied three times.
        [Fact]
        public void MoveCopiesOneWordAtATime()
        {
            var m = Run(" MOVE 1000(3)", x =>
            {
                x.I[0].Value = 1001;
                for (int i = 0; i < 4; i++)
                    x.Memory[1000 + i] = new MIXWord(7 + i);
            });
            Assert.Equal(new[] { 7, 7, 7, 7 }, Enumerable.Range(1000, 4).Select(a => m.Memory[a].Value));
            Assert.Equal(1004, m.I[0].Value);
        }

        // The shift examples of section 1.3.1, run in sequence.
        [Fact]
        public void ShiftsFollowTheBookExample()
        {
            var m = new MIXMachine();
            Copy(Word(1, 1, 2, 3, 4, 5), m.A);
            Copy(Word(-1, 6, 7, 8, 9, 10), m.X);

            void Shift(int f, int count, MIXWord a, MIXWord x)
            {
                Execute(m, 6, count, f);
                Assert.Equal(a.ToString(), m.A.ToString());
                Assert.Equal(x.ToString(), m.X.ToString());
            }

            Shift(3, 1, Word(1, 0, 1, 2, 3, 4), Word(-1, 5, 6, 7, 8, 9));     // SRAX 1
            Shift(0, 2, Word(1, 2, 3, 4, 0, 0), Word(-1, 5, 6, 7, 8, 9));     // SLA 2
            Shift(5, 4, Word(1, 6, 7, 8, 9, 2), Word(-1, 3, 4, 0, 0, 5));     // SRC 4
            Shift(1, 2, Word(1, 0, 0, 6, 7, 8), Word(-1, 3, 4, 0, 0, 5));     // SRA 2
            Shift(4, 501, Word(1, 0, 6, 7, 8, 3), Word(-1, 4, 0, 0, 5, 0));   // SLC 501
        }

        // The conversion examples of section 1.3.1: NUM 0, INCA 1, CHAR 0.
        [Fact]
        public void CharConvertsBackToCharacterCodes()
        {
            var m = Run(" NUM 0\n INCA 1\n CHAR 0", x =>
            {
                Copy(Word(-1, 0, 0, 31, 32, 39), x.A);
                Copy(Word(1, 37, 57, 47, 30, 30), x.X);
            }, 3);
            Assert.Equal(Word(-1, 30, 30, 31, 32, 39).ToString(), m.A.ToString());
            Assert.Equal(Word(1, 37, 37, 36, 39, 39).ToString(), m.X.ToString());
        }

        // "Overflow is possible" (p.138): the toggle goes on when the number does not fit, and stays on otherwise.
        [Fact]
        public void NumSetsTheOverflowToggleWhenTheNumberDoesNotFit()
        {
            var m = Run(" NUM", x =>
            {
                Copy(Word(1, 39, 39, 39, 39, 39), x.A);
                Copy(Word(1, 39, 39, 39, 39, 39), x.X);
            });
            Assert.True(m.Overflow);
        }

        [Fact]
        public void NumLeavesTheOverflowToggleAloneWhenTheNumberFits()
        {
            var m = Run(" ADD 2000\n NUM", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); }, 1);
            Assert.True(m.Overflow);
            Copy(Word(1, 30, 30, 30, 30, 31), m.A);
            Copy(Word(1, 30, 30, 30, 30, 30), m.X);
            m.Step();
            Assert.True(m.Overflow);
        }

        // NUM keeps the remainder modulo b^5 when the number does not fit.
        [Fact]
        public void NumOverflowKeepsTheRemainderModuloBToTheFifth()
        {
            var m = Run(" NUM", x =>
            {
                Copy(Word(1, 39, 39, 39, 39, 39), x.A);
                Copy(Word(1, 39, 39, 39, 39, 39), x.X);
            });
            Assert.Equal((int)(9999999999L % (1L << 30)), m.A.Value);
        }

        // Timing (p.138): loads, stores, shifts and comparisons take 2 units; MUL, NUM and CHAR 10; DIV 12; the rest, HLT included, 1.
        [Fact]
        public void EveryInstructionTakesTheTimeTheBookGives()
        {
            static int Expected(string name) =>
                name is "ADD" or "SUB" || name.StartsWith("LD") || name.StartsWith("ST") || name.StartsWith("CMP")
                    || name is "SLA" or "SRA" or "SLAX" or "SRAX" or "SLC" or "SRC" ? 2
                : name is "MUL" or "NUM" or "CHAR" ? 10
                : name == "DIV" ? 12
                : 1;

            Assert.All(MIXMachine.INSTRUCTION_LIST, i => Assert.True(Expected(i.Name) == i.Time, i.Name + " takes " + i.Time));
        }

        [Theory]
        [InlineData(" MOVE 2000(3)", 7)]
        [InlineData(" MOVE 2000(0)", 1)]
        [InlineData(" HLT", 1)]
        public void ExecutionTime(string code, int units) =>
            Assert.Equal(units, Run(code, m => m.I[0].Value = 1000).ExecutionTime);

        // STJ stores the sign + for a field that starts at 0, then the low bytes of rJ like any other store.
        [Fact]
        public void StjOfTheSignOnlyStoresPlus()
        {
            var m = Run(" STJ 2000(0:0)", x => { x.J.Value = 1; x.Memory[2000] = Number(-1, 7); });
            Assert.Equal("+", SignOf(m.Memory[2000]));
            Assert.Equal(7, m.Memory[2000].UnsignedValue);
        }

        [Fact]
        public void StjOfTheSignAndTheFirstByteStoresPlusAndTheLastByteOfRJ()
        {
            var m = Run(" STJ 2000(0:1)", x => { x.J.Value = 100; x.Memory[2000] = Number(-1, 0); });
            Assert.Equal("+", SignOf(m.Memory[2000]));
            Assert.Equal(100 % 64, m.Memory[2000][1]);
        }

        // The time is that of the instruction as fetched, even when MOVE overwrites its own word.
        [Fact]
        public void AMoveThatOverwritesItselfTakesTheTimeOfTheInstructionFetched()
        {
            var m = Run(" MOVE 1000(1)", x => { x.I[0].Value = 0; x.Memory[1000] = Number(1, 0); });
            Assert.Equal(3, m.ExecutionTime);
        }

        // An instruction word whose C and F select no operation stops the machine where it is.
        [Theory]
        [InlineData(5, 9)]
        [InlineData(39, 10)]
        [InlineData(1, 6)]
        [InlineData(56, 6)]
        public void AnUndefinedInstructionStopsTheMachine(int c, int f)
        {
            var m = new MIXMachine();
            m.Memory[0][4] = f;
            m.Memory[0][5] = c;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(0, m.PC);
        }

        // What section 1.3.1 leaves undefined stops the machine too: a field that is not
        // (L:R) with L <= R <= 5 (p.127), an index other than 0 to 6 (p.127), an address
        // outside 0 to 3999 (p.127), and an LDi that would set bytes 1, 2 or 3 (p.129).
        [Theory]
        [InlineData(8, 2000, 0, 2 * 8 + 1)]
        [InlineData(8, 2000, 0, 0 * 8 + 7)]
        [InlineData(8, 2000, 0, 7 * 8 + 7)]
        [InlineData(24, 2000, 0, 2 * 8 + 1)]
        [InlineData(24, 2000, 0, 0 * 8 + 6)]
        [InlineData(1, 2000, 0, 0 * 8 + 7)]
        [InlineData(56, 2000, 0, 5 * 8 + 6)]
        [InlineData(8, 2000, 7, 5)]
        [InlineData(8, 3999, 1, 5)]
        [InlineData(8, 0, 2, 5)]
        [InlineData(9, 2000, 0, 5)]
        [InlineData(17, 2000, 0, 5)]
        public void AnUndefinedOperandStopsTheMachine(int c, int address, int i, int f)
        {
            var m = new MIXMachine();
            m.Memory[2000] = Number(-1, 123456789);
            m.A.Value = 5;
            m.I[0].Value = 1;
            m.I[1].Value = -1;
            m.Memory[0] = Word(1, address / 64, address % 64, i, f, c);
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(0, m.PC);
            Assert.Equal(5, m.A.Value);
            Assert.Equal(-123456789, m.Memory[2000].Value);
        }

        // The rest of what 1.3.1 leaves undefined: an M that does not fit two bytes (p.127),
        // MOVE or IN/OUT reaching past either end of memory (p.127), a unit that does not
        // exist (p.137), an INCi, DECi, ENTi or ENNi result that does not fit rIi (p.133),
        // and a jump, or the next instruction, outside 0 to 3999 (p.127).
        // Each case runs one word at location 3998 with rI1 = i1 and rI2 = i2.
        [Theory]
        [InlineData(48, 4095, 1, 2, 1, 0)]         // ENTA 4095,1: M = 4096
        [InlineData(7, 3999, 0, 2, 1000, 0)]       // MOVE 3999(2): source runs past 3999
        [InlineData(7, 1000, 0, 2, 3999, 0)]       // MOVE 1000(2) to 3999: target runs past 3999
        [InlineData(36, 3990, 0, 16, 0, 0)]        // IN 3990(16): card buffer runs past 3999
        [InlineData(37, 0, 2, 18, 0, -1)]          // OUT -1(18)
        [InlineData(36, 2000, 0, 21, 0, 0)]        // IN 2000(21): no unit 21
        [InlineData(35, 0, 0, 25, 0, 0)]           // IOC 0(25)
        [InlineData(39, 4000, 0, 0, 0, 0)]         // JMP 4000
        [InlineData(39, 0, 2, 0, 0, -1)]           // JMP -1
        [InlineData(49, 100, 0, 0, 4000, 0)]       // INC1 100 with rI1 = 4000
        [InlineData(49, 100, 0, 1, -4000, 0)]      // DEC1 100 with rI1 = -4000
        [InlineData(49, 4095, 2, 2, 0, 1)]         // ENT1 4095,2 with rI2 = 1
        [InlineData(50, 4095, 1, 3, 1, 0)]         // ENN2 4095,1 with rI1 = 1
        [InlineData(6, 0, 2, 0, 0, -1)]            // SLA -1: a shift count must be nonnegative (p.135)
        public void AnUndefinedEffectStopsTheMachine(int c, int address, int i, int f, int i1, int i2)
        {
            var m = new MIXMachine();
            m.I[0].Value = i1;
            m.I[1].Value = i2;
            m.Memory[3998] = Word(1, address / 64, address % 64, i, f, c);
            m.Memory[3999] = Number(1, 77);
            m.PC = 3998;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(3998, m.PC);
            Assert.Equal(0, m.J.Value);
            Assert.Equal(i1, m.I[0].Value);
            Assert.Equal(i2, m.I[1].Value);
            Assert.Equal(77, m.Memory[3999].Value);
        }

        // An instruction in location 3999 takes effect; there is no next location, so the machine stops.
        [Fact]
        public void RunningPastTheLastLocationStopsTheMachine()
        {
            var m = new MIXMachine();
            m.Memory[3999] = Word(1, 0, 1, 0, 0, 49);   // INC1 1
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(4000, m.PC);
            Assert.Equal(1, m.I[0].Value);
        }

        // A jump outside memory does not happen: PC, rJ and the overflow toggle stay as they were.
        [Fact]
        public void AJumpOnOverflowOutsideMemoryKeepsTheToggle()
        {
            var m = Run(" ADD 2000\n JOV 4000,1", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); x.I[0].Value = 1; x.Running = true; }, 2);
            Assert.False(m.Running);
            Assert.Equal(1, m.PC);
            Assert.True(m.Overflow);
            Assert.Equal(0, m.J.Value);
        }

        // A jump not taken in location 3999 goes on like any other instruction there: it takes effect
        // and the machine stops at 4000, with the jump's side effects and its time kept.
        [Fact]
        public void AJumpNotTakenInTheLastLocationCompletes()
        {
            var m = Run(" ADD 2000", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); });
            Assert.True(m.Overflow);
            long time = m.ExecutionTime;
            m.Memory[3999] = Word(1, 46, 56, 0, 3, 39);   // JNOV 3000 with the toggle on: not taken, toggle off
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Overflow);
            Assert.False(m.Running);
            Assert.Equal(4000, m.PC);
            Assert.Equal(0, m.J.Value);
            Assert.Equal(time + 1, m.ExecutionTime);
        }

        // JMP and JSJ always jump, so one to 4000 from location 3999 is a jump outside memory.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void AJumpToThePlaceAfterTheLastLocationIsUndone(int f)
        {
            var m = new MIXMachine();
            m.Memory[3999] = Word(1, 62, 32, 0, f, 39);   // JMP or JSJ 4000
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(3999, m.PC);
            Assert.Equal(0, m.J.Value);
        }

        // rJ is 4000 after a jump from 3999, so a jump taken to 4000 can leave it as it was.
        [Fact]
        public void AJumpTakenOutsideMemoryIsUndoneEvenWhenRJDoesNotChange()
        {
            var m = Run(" ADD 2000", x => { x.A.Value = MIXWord.MaxValue; x.Memory[2000] = new MIXWord(2); });
            Assert.True(m.Overflow);
            m.J.Value = 4000;
            m.Memory[3999] = Word(1, 62, 32, 0, 2, 39);   // JOV 4000 with the toggle on: taken
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(3999, m.PC);
            Assert.True(m.Overflow);
            Assert.Equal(4000, m.J.Value);
        }

        [Fact]
        public void JBusNotTakenInTheLastLocationCompletes()
        {
            var m = new MIXMachine();
            m.Memory[3999] = Word(1, 46, 56, 0, 0, 34);   // JBUS 3000(0): devices are never busy
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(4000, m.PC);
            Assert.Equal(0, m.J.Value);
            Assert.Equal(1, m.ExecutionTime);
        }

        // With PC outside memory there is no instruction: the machine stops instead of failing.
        [Theory]
        [InlineData(-1)]
        [InlineData(4000)]
        public void StepWithPcOutsideMemoryStopsTheMachine(int pc)
        {
            var m = new MIXMachine();
            m.PC = pc;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(pc, m.PC);
        }

        [Fact]
        public void HaltInTheLastLocationIsNotAnError()
        {
            var m = new MIXMachine();
            m.Memory[3999] = Word(1, 0, 0, 0, 2, 5);    // HLT
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(4000, m.PC);
        }

        [Theory]
        [InlineData(" JL 4000", 0)]                // a jump not taken never goes to M
        [InlineData(" INC1 95", 4000)]
        [InlineData(" ENN1 4095", 0)]
        [InlineData(" MOVE 3998(2)", 1000)]
        public void AnEffectThatFitsGoesOn(string code, int i1)
        {
            var m = Run(code, x => { x.I[0].Value = i1; x.Running = true; });
            Assert.True(m.Running);
            Assert.Equal(1, m.PC);
        }

        [Theory]
        [InlineData(" LD1 2000(4:5)", 63 * 64 + 63)]
        [InlineData(" LD1 2000(0:0)", 0)]
        public void LoadingAnIndexRegisterThatFitsGoesOn(string code, int value)
        {
            var m = Run(code, x => x.Memory[2000] = Number(-1, 123456789 / 4096 * 4096 + 63 * 64 + 63));
            Assert.Equal(1, m.PC);
            Assert.Equal(value, Math.Abs(m.I[0].Value));
        }

        [Fact]
        public void MoveCopiesMinusZero() =>
            Assert.Equal(MinusZero, Run(" MOVE 2000", m => { m.Memory[2000] = Number(-1, 0); m.I[0].Value = 1000; }).Memory[1000].ToString());

        // NUM example of section 1.3.1.
        [Fact]
        public void NumConvertsCharacterCodes()
        {
            var m = Run(" NUM", x =>
            {
                Copy(Word(-1, 0, 0, 31, 32, 39), x.A);
                Copy(Word(1, 37, 57, 47, 30, 30), x.X);
            });
            Assert.Equal(-12977700, m.A.Value);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        public void CompareIndexUsesTheSignOfTheRegister(int r) =>
            Assert.Equal(Comparison.LESS, Run(" CMP" + r + " 2000", m => m.I[r - 1].Value = -5).CI);

        [Fact]
        public void CompareASignOnlyIsAlwaysEqual() =>
            Assert.Equal(Comparison.EQUAL, Run(" CMPA 2000(0:0)", m => { m.A.Value = -5; m.Memory[2000] = new MIXWord(5); }).CI);

        [Fact]
        public void CompareXSignOnlyIsAlwaysEqual() =>
            Assert.Equal(Comparison.EQUAL, Run(" CMPX 2000(0:0)", m => { m.X.Value = -5; m.Memory[2000] = new MIXWord(5); }).CI);
    }
}
