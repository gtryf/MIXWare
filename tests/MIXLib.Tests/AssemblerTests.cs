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

        static string Errors(string source) => string.Join("; ", Assemble(source + "\n END 0\n").Errors.Select(e => e.Text));

        // Local symbols: dB refers to the closest previous dH, never to a dH on the same line.
        [Fact]
        public void BackwardLocalSymbolSkipsItsOwnLine() =>
            Assert.Equal(0, At(Assemble("2H NOP\n2H JMP 2B\n END 0\n"), 1)[0, 2]);

        [Fact]
        public void ForwardLocalSymbolSkipsItsOwnLine() =>
            Assert.Equal(2, At(Assemble("2H JMP 2F\n NOP\n2H NOP\n END 0\n"), 0)[0, 2]);

        // The example in the remarks after Program P: these three lines are equivalent to MOVE *-3(10).
        [Fact]
        public void LocalSymbolsFollowTheBookExample()
        {
            var p = Assemble(" ORIG 100\n2H EQU 10\n2H MOVE 2F(2B)\n2H EQU 2B-3\n END 0\n");
            Assert.Empty(p.Errors);
            var w = At(p, 100);
            Assert.Equal(97, w[0, 2]);
            Assert.Equal(10, w[4]);
            Assert.Equal(7, w[5]);
        }

        [Fact]
        public void BackwardLocalSymbolWithNoPreviousLineIsAnError() =>
            Assert.NotEqual("", Errors("2H JMP 2B"));

        // Rule 6(a): the A-part may be vacuous.
        [Theory]
        [InlineData(" LDA ,1", 1, 5)]
        [InlineData(" LDA (1:3)", 0, 11)]
        [InlineData(" LDA", 0, 5)]
        public void AVacuousAddressIsZero(string source, int index, int field)
        {
            var p = Assemble(source + "\n END 0\n");
            Assert.Empty(p.Errors);
            var w = At(p, 0);
            Assert.Equal(0, w[0, 2]);
            Assert.Equal(index, w[3]);
            Assert.Equal(field, w[4]);
        }

        // Rule 10: a label must be a symbol that has not been defined before.
        [Theory]
        [InlineData("A NOP\nA NOP")]
        [InlineData("A EQU 5\nA NOP")]
        [InlineData("A NOP\nA EQU 5")]
        public void ALabelDefinedTwiceIsAnError(string source) =>
            Assert.NotEqual("", Errors(source));

        // Rule 12: a literal is a W-value enclosed between "=" signs.
        [Fact]
        public void AnUnclosedLiteralIsAnError() =>
            Assert.NotEqual("", Errors(" LDA =5"));

        // Note after rule 13: a future reference may only be used alone as the A-part.
        [Theory]
        [InlineData(" LDA X+1\nX CON 0")]
        [InlineData(" LDA 2F+1\n2H CON 0")]
        [InlineData(" CON X\nX CON 0")]
        public void AFutureReferenceInsideAnExpressionIsAnError(string source) =>
            Assert.NotEqual("", Errors(source));

        [Fact]
        public void AFutureReferenceMayHaveAnIndexAndAField()
        {
            var p = Assemble(" LDA X,2(1:3)\nX CON 0\n END 0\n");
            Assert.Empty(p.Errors);
            var w = At(p, 0);
            Assert.Equal(1, w[0, 2]);
            Assert.Equal(2, w[3]);
            Assert.Equal(11, w[4]);
        }

        // Rule 6(c): a future reference denotes the eventual equivalent of the symbol, sign included.
        [Fact]
        public void AFutureReferenceKeepsTheSignOfItsSymbol() =>
            Assert.Equal("-", SignOf(At(Assemble(" ENTA X\nX EQU -5\n END 0\n"), 0)));

        // Rule 11(f): a label on END denotes the first location after the inserted words.
        [Fact]
        public void TheLabelOnEndFollowsTheInsertedWords() =>
            Assert.Equal(2, Assemble(" LDA =5=\nB END 0\n").SymbolTable["B"].Value);

        [Fact]
        public void AReferenceToTheEndLabelFollowsTheInsertedWords() =>
            Assert.Equal(3, At(Assemble(" LDA =5=\n JMP B\nB END 0\n"), 1)[0, 2]);

        // The label on END counts the inserted words in END's own operand too.
        [Fact]
        public void TheEndLabelInTheEndOperandFollowsTheInsertedWords() =>
            Assert.Equal(0, Assemble(" LDA =5=\nB END B-2\n").StartLoc.Value);

        [Theory]
        [InlineData(" END -1")]
        [InlineData(" END 4000")]
        public void TheStartLocationMustBeInMemory(string source) =>
            Assert.NotEmpty(Assemble(source + "\n").Errors);

        // Operands that do not fit are errors with a line number, never exceptions.
        [Theory]
        [InlineData(" LDA 5000")]
        [InlineData(" LDA -5000")]
        [InlineData(" LDA 0,64")]
        [InlineData(" LDA 0,-1")]
        [InlineData(" LDA 0(64)")]
        [InlineData(" CON 1073741824")]
        [InlineData("X EQU 100000\n LDA X")]
        [InlineData(" LDA X\nX EQU 100000")]
        [InlineData(" ALF  hello")]
        [InlineData(" ALF")]
        public void AnOperandThatDoesNotFitIsAnError(string source) =>
            Assert.NotEmpty(Assemble(source + "\n END 0\n").Errors);

        // Every word of the program is in memory: ORIG, the program itself and the inserted words.
        [Theory]
        [InlineData(" ORIG 4000\n NOP")]
        [InlineData(" ORIG -1\n NOP")]
        [InlineData(" LDA =5=\n ORIG 3999\n NOP")]
        [InlineData(" ORIG 3999\n NOP\n NOP")]
        public void AWordOutsideMemoryIsAnError(string source) =>
            Assert.NotEmpty(Assemble(source + "\n END 0\n").Errors);

        [Fact]
        public void TheLastLocationIsInMemory() =>
            Assert.Empty(Assemble(" ORIG 3999\n NOP\n END 3999\n").Errors);

        // A field of a W-value is (L:R) with 0 <= L <= R <= 5.
        [Theory]
        [InlineData(" CON 1(2:1)")]
        [InlineData(" CON 1(0:6)")]
        [InlineData(" CON 1,2(3:1)")]
        public void AnInvalidFieldInAWValueIsAnError(string source) =>
            Assert.NotEmpty(Assemble(source + "\n END 0\n").Errors);

        // A field that is given counts, a negative one included; only a missing field means the default.
        [Theory]
        [InlineData(" CON 1(-8)")]
        [InlineData(" CON 1(-1)")]
        [InlineData(" LDA 0(-8)")]
        [InlineData(" LDA 0(-1)")]
        public void ASuppliedNegativeFieldIsAnError(string source) =>
            Assert.NotEmpty(Assemble(source + "\n END 0\n").Errors);

        [Fact]
        public void AFutureReferenceKeepsMinusZero() =>
            Assert.Equal("-", SignOf(At(Assemble(" ENTA Z\nZ EQU -0\n END 0\n"), 0)));

        // Rules 11(f) and 13: an undefined symbol becomes a CON 0 inserted before END.
        [Fact]
        public void UndefinedSymbolsAreInsertedBeforeEnd() =>
            Assert.Equal(1, At(Assemble(" JMP A\nB END 0\n"), 0)[0, 2]);
    }
}
