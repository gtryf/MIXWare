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

        // Timing: loads, stores, shifts and comparisons take 2 units; MUL, NUM and CHAR 10; DIV 12; the rest 1.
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
