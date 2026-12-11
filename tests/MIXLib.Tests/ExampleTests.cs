using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>The example programs in Examples/, run on the data the book gives for them.</summary>
    public class ExampleTests
    {
        const int CardReader = 16, Printer = 18;

        static string Example(string name)
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string path = Path.Combine(dir.FullName, "Examples", name);
                if (File.Exists(path))
                    return path;
            }
            throw new FileNotFoundException(name);
        }

        [Fact]
        public void ProgramAMultipliesThePermutationsOfTheBook()
        {
            // TAOCP Vol. 1, section 1.3.3: (a c f g)(b c d)(a e d)(f a d e)(b g f a e) = (a d g)(c e b).
            var p = Assemble(File.ReadAllText(Example("perms.mixal")));
            Assert.Empty(p.Errors);

            var m = new MIXMachine();
            var printed = new MemoryStream();
            m.RedirectDevice(CardReader, new MemoryStream(File.ReadAllBytes(Example("perms-input.deck"))));
            m.RedirectDevice(Printer, printed);
            m.LoadImage(p.Assembly.ToList());
            m.PC = p.StartLoc.Value;
            m.Run();

            var lines = Encoding.ASCII.GetString(printed.ToArray())
                .Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            Assert.Equal("    (    A    D    G)        (    C    E    B)", lines.Last());
        }
        [Fact]
        public void EasterGivesTheDatesOfEasterAndLeavesRoomForTheCardLoader()
        {
            // Exercise 1.3.2-14: the date of Easter for the years 2000 to 2050.
            var p = Assemble(File.ReadAllText(Example("easter.mixal")));
            Assert.Empty(p.Errors);
            Assert.All(p.Assembly, cell => Assert.True(cell.Location > 100, "the card loader uses locations 0 to 100"));

            var m = new MIXMachine();
            var printed = new MemoryStream();
            m.RedirectDevice(Printer, printed);
            m.LoadImage(p.Assembly.ToList());
            m.PC = p.StartLoc.Value;
            m.Run();

            var lines = Encoding.ASCII.GetString(printed.ToArray())
                .Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            Assert.Equal(51, lines.Count);
            Assert.Equal("23   APRIL,    02000", lines[0]);
            Assert.Equal("31   MARCH,    02024", lines[24]);
            Assert.Equal("20   APRIL,    02025", lines[25]);
        }

        [Fact]
        public void ProgramMHasTheProfileAndTheTimeTheBookGives()
        {
            // TAOCP Vol. 1, section 1.3.2, Program M: the "Times" column for locations 3000-3009
            // and the running time (5 + 5n + 3A)u.
            // n = 5, X[1..5] = 5,4,3,2,1: scanning k = 4..1 the maximum changes every time, so A = 4.
            string driver = "\n ORIG 1001\n CON 5\n CON 4\n CON 3\n CON 2\n CON 1\n ORIG 3500\nDRIVE ENT1 5\n JMP MAXIMUM\n HLT\n END DRIVE\n";
            var p = Assemble(File.ReadAllText(Example("maximum.mixal")) + driver);
            Assert.Empty(p.Errors);

            var m = new MIXMachine { Messages = new StringWriter() };
            m.LoadImage(p.Assembly.ToList());
            m.PC = p.StartLoc.Value;
            Assert.Equal(StopReason.Halted, m.Run());

            int n = 5, A = 4;
            Assert.Equal(new long[] { 1, 1, 1, n - 1, n - 1, A + 1, A + 1, n, n, 1 }, m.ExecutionCounts.Skip(3000).Take(10));
            Assert.Equal(5 + 5 * n + 3 * A, m.ExecutionUnits.Skip(3000).Take(10).Sum());
            Assert.Equal(5, m.A.Value);     // the maximum
            Assert.Equal(1, m.I[1].Value);  // rI2 = j = 1
        }

        [Fact]
        public void ProgramPPrintsTheTableTheBookShows()
        {
            // TAOCP Vol. 1, section 1.3.2, Program P and its output.
            var p = Assemble(File.ReadAllText(Example("primes.mixal")));
            Assert.Empty(p.Errors);

            var m = new MIXMachine { Messages = new StringWriter() };
            var printed = new MemoryStream();
            m.RedirectDevice(Printer, printed);
            m.LoadImage(p.Assembly.ToList());
            m.PC = p.StartLoc.Value;
            Assert.Equal(StopReason.Halted, m.Run());

            var lines = Encoding.ASCII.GetString(printed.ToArray())
                .Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            Assert.Equal("FIRST FIVE HUNDRED PRIMES", lines[0]);
            Assert.Equal("0002 0233 0547 0877 1229 1597 1993 2371 2749 3187", Regex.Replace(lines[1], " +", " "));
            Assert.Equal("0229 0541 0863 1223 1583 1987 2357 2741 3181 3571", Regex.Replace(lines.Last(), " +", " "));
            Assert.Equal(51, lines.Count);
        }
    }
}
