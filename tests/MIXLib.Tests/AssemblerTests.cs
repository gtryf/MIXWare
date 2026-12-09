using System.Linq;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>MIXAL as defined by the rules at the end of TAOCP Vol. 1, section 1.3.2.</summary>
    public class AssemblerTests
    {
        static string Constant(string expression)
        {
            var p = Assemble(" CON " + expression + "\n END 0\n");
            Assert.Empty(p.Errors);
            return p.Assembly.First().Contents.Value.ToString();
        }

        static MIXWord At(Parser.Parser p, int location) => p.Assembly.First(c => c.Location == location).Contents;

        // Rule 5 examples.
        [Theory]
        [InlineData("-1+5", "4")]
        [InlineData("-1+5*20/6", "13")]
        [InlineData("1:3", "11")]
        public void ExpressionsAreEvaluatedLeftToRight(string expression, string expected) =>
            Assert.Equal(expected, Constant(expression));

        // Rule 5 defines each operator by a short MIX program, so results wrap and keep signs as the machine does.
        [Theory]
        [InlineData("100*100", "10000")]
        [InlineData("1000/2", "500")]
        [InlineData("-7/2", "-3")]
        [InlineData("65536*65536", "0")]
        [InlineData("1073741823+2", "1")]
        [InlineData("-1:3", "-5")]
        public void OperatorsWorkOnFullWords(string expression, string expected) =>
            Assert.Equal(expected, Constant(expression));

        [Theory]
        [InlineData("-0*5")]
        [InlineData("-0/5")]
        [InlineData("-5+5")]
        [InlineData("5-5", false)]
        public void AZeroResultHasTheSignTheMachineWouldGiveIt(string expression, bool negative = true)
        {
            var p = Assemble(" CON " + expression + "\n END 0\n");
            Assert.Empty(p.Errors);
            Assert.Equal(negative ? MinusZero : PlusZero, p.Assembly.First().Contents.ToString());
        }

        [Theory]
        [InlineData("1/0")]
        [InlineData("1//0")]
        [InlineData("3//2")]
        public void DivisionWithNoDefinedResultIsAnError(string expression) =>
            Assert.NotEmpty(Assemble(" CON " + expression + "\n END 0\n").Errors);

        [Fact]
        public void DoubleSlashGivesAFraction() =>
            Assert.Equal(((1L << 30) / 3).ToString(), Constant("1//3"));

        // Rule 9 examples.
        [Theory]
        [InlineData("1", 1)]
        [InlineData("1,-1000(0:2)", -(1000 * (1 << 18) + 1))]
        [InlineData("-1000(0:2),1", 1)]
        public void WValues(string w, int expected) =>
            Assert.Equal(expected.ToString(), Constant(w));

        [Theory]
        [InlineData(" CON -0")]
        [InlineData(" CON -0(0:2)")]
        [InlineData("A EQU -0\n CON A")]
        public void MinusZeroConstants(string source) =>
            Assert.Equal(MinusZero, Assemble(source + "\n END 0\n").Assembly.First().Contents.ToString());

        [Fact]
        public void MinusZeroLiteral() =>
            Assert.Equal(MinusZero, At(Assemble(" LDA =-0=\n END 0\n"), 1).ToString());

        [Fact]
        public void MinusZeroAddressKeepsItsSign() =>
            Assert.Equal("-", SignOf(Assemble(" ENTA -0\n END 0\n").Assembly.First().Contents));

        // Rules 11(f) and 13: an undefined symbol becomes a CON 0 inserted before END.
        [Fact]
        public void UndefinedSymbolsAreInsertedBeforeEnd() =>
            Assert.Equal(1, At(Assemble(" JMP A\nB END 0\n"), 0)[0, 2]);
    }
}
