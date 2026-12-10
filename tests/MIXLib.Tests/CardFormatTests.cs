using System.Linq;
using MIXLib.Parser;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>MIXAL punched on cards (TAOCP 1.3.2, p.152): LOC in columns 1-10, OP in 12-15, ADDRESS from 17.</summary>
    public class CardFormatTests
    {
        static string Card(string loc, string op, string rest) => loc.PadRight(10) + " " + op.PadRight(4) + " " + rest;

        [Fact]
        public void RemarksAfterAnEmptyAddressAreIgnored() =>
            Assert.Equal(" HLT", CardFormat.ToTerminal(Card("", "HLT", "      Done.")));

        [Fact]
        public void TheAddressEndsAtTheFirstBlank() =>
            Assert.Equal("START LDA 2000,1(0:3)", CardFormat.ToTerminal(Card("START", "LDA", "2000,1(0:3) Load it.")));

        [Fact]
        public void AlfTakesColumnsSeventeenToTwentyOne() =>
            Assert.Equal("LPREN ALF      (", CardFormat.ToTerminal(Card("LPREN", "ALF", "    (  remarks")));

        [Fact]
        public void ACommentCardIsKept() =>
            Assert.Equal("* EXAMPLE PROGRAM", CardFormat.ToTerminal("* EXAMPLE PROGRAM"));

        [Fact]
        public void ACardProgramAssemblesLikeItsTerminalForm()
        {
            string cards = string.Join("\n",
                "* PROGRAM ON CARDS",
                Card("PRINTER", "EQU", "18"),
                Card("", "ORIG", "1000"),
                Card("START", "LDA", "WORD        Remarks."),
                Card("", "OUT", "MSG(PRINTER)"),
                Card("", "HLT", "            Stop here."),
                Card("WORD", "CON", "-5"),
                Card("MSG", "ALF", " HI  "),
                Card("", "END", "START"), "");
            string terminal = string.Join("\n",
                "PRINTER EQU 18", " ORIG 1000", "START LDA WORD", " OUT MSG(PRINTER)", " HLT",
                "WORD CON -5", "MSG ALF   HI  ", " END START", "");

            var fromCards = Assemble(CardFormat.Convert(cards));
            var fromTerminal = Assemble(terminal);
            Assert.Empty(fromCards.Errors);
            Assert.Equal(
                fromTerminal.Assembly.OrderBy(c => c.Location).Select(c => c.Location + ":" + c.Contents),
                fromCards.Assembly.OrderBy(c => c.Location).Select(c => c.Location + ":" + c.Contents));
        }
    }
}
