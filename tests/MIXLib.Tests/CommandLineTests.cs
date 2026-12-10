using System.Collections.Generic;
using MIXLib.Util;
using Xunit;

namespace MIXLib.Tests
{
    /// <summary>The command line shared by MIXAsm and MIX: -switch:value options and file names.</summary>
    public class CommandLineTests
    {
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string> { { "-o", "--output" }, { "-f", "--format" } };

        static Dictionary<string, string> Split(string args) =>
            CommandLineHelper.SplitCommandLine("MIXAsm.dll " + args, Aliases, true);

        [Fact]
        public void AWindowsPathIsAFileName()
        {
            var cl = Split(@"C:\Work\Primes.mixal");
            Assert.True(cl.ContainsKey(@"C:\Work\Primes.mixal"));
            Assert.Null(cl[@"C:\Work\Primes.mixal"]);
        }

        [Fact]
        public void AnAbsoluteUnixPathIsAFileName() =>
            Assert.True(Split("/home/me/Primes.mixal").ContainsKey("/home/me/Primes.mixal"));

        [Fact]
        public void ASwitchValueMayHoldAColonAndKeepsItsCase()
        {
            var cl = Split(@"-O:C:\Out\Primes.BIN -F:binary");
            Assert.Equal(@"C:\Out\Primes.BIN", cl["--output"]);
            Assert.Equal("binary", cl["--format"]);
        }

        [Fact]
        public void AQuotedPathMayHoldSpaces() =>
            Assert.True(Split("\"C:\\My Programs\\a.mixal\"").ContainsKey(@"C:\My Programs\a.mixal"));
    }
}
