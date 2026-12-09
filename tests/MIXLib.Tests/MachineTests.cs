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
