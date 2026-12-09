using System;
using System.IO;
using System.Linq;
using System.Text;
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
    }
}
