using System;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>The jump operators of TAOCP Vol. 1, section 1.3.1 (C = 39 to 47).</summary>
    public class JumpTests
    {
        // A jump taken goes to M and sets rJ to the location after the jump; a jump not taken goes on and leaves rJ alone.
        static void AssertJump(MIXMachine m, bool taken, int jumpAt)
        {
            Assert.Equal(taken ? 3000 : jumpAt + 1, m.PC);
            Assert.Equal(taken ? jumpAt + 1 : 0, m.J.Value);
        }

        // rA against location 2000 sets the comparison indicator.
        [Theory]
        [InlineData("JL", 1, 2, true)]
        [InlineData("JL", 2, 2, false)]
        [InlineData("JL", 3, 2, false)]
        [InlineData("JE", 1, 2, false)]
        [InlineData("JE", 2, 2, true)]
        [InlineData("JE", 3, 2, false)]
        [InlineData("JG", 1, 2, false)]
        [InlineData("JG", 2, 2, false)]
        [InlineData("JG", 3, 2, true)]
        [InlineData("JGE", 1, 2, false)]
        [InlineData("JGE", 2, 2, true)]
        [InlineData("JGE", 3, 2, true)]
        [InlineData("JNE", 1, 2, true)]
        [InlineData("JNE", 2, 2, false)]
        [InlineData("JNE", 3, 2, true)]
        [InlineData("JLE", 1, 2, true)]
        [InlineData("JLE", 2, 2, true)]
        [InlineData("JLE", 3, 2, false)]
        public void AComparisonJumpFollowsTheIndicator(string op, int a, int m, bool taken) =>
            AssertJump(Run(" CMPA 2000\n " + op + " 3000", x => { x.A.Value = a; x.Memory[2000] = new MIXWord(m); }, 2), taken, 1);

        [Fact]
        public void PlusZeroAndMinusZeroCompareEqual() =>
            AssertJump(Run(" CMPA 2000\n JE 3000", x => x.Memory[2000] = Number(-1, 0), 2), true, 1);

        [Fact]
        public void JumpAlwaysJumpsAndSetsRegisterJ() =>
            AssertJump(Run(" JMP 3000"), true, 0);

        [Fact]
        public void AJumpAddsTheIndexRegister() =>
            Assert.Equal(3005, Run(" JMP 3000,1", x => x.I[0].Value = 5).PC);

        static MIXWord Register(MIXMachine m, string r) =>
            r == "A" ? m.A : r == "X" ? m.X : m.I[int.Parse(r) - 1];

        // Minus zero counts as zero: it is neither negative nor positive.
        [Theory]
        [InlineData("N", "-5")]
        [InlineData("Z", "-0 +0")]
        [InlineData("P", "+5")]
        [InlineData("NN", "-0 +0 +5")]
        [InlineData("NZ", "-5 +5")]
        [InlineData("NP", "-5 -0 +0")]
        public void ARegisterJumpTestsTheSignOfTheRegister(string condition, string jumpsOn)
        {
            foreach (string r in new[] { "A", "X", "1", "2", "3", "4", "5", "6" })
                foreach (string v in new[] { "-5", "-0", "+0", "+5" })
                {
                    var m = Run(" J" + r + condition + " 3000",
                        x => Copy(Number(v[0] == '-' ? -1 : 1, v[1] - '0'), Register(x, r)));
                    bool taken = Array.IndexOf(jumpsOn.Split(' '), v) >= 0;
                    Assert.True(taken == (m.PC == 3000), $"J{r}{condition} with {v}");
                    Assert.True((taken ? 1 : 0) == m.J.Value, $"rJ after J{r}{condition} with {v}");
                }
        }
    }
}
