using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MIXSession;
using Xunit;
using static MIXSession.Tests.TestSession;

namespace MIXSession.Tests
{
    public class RunTests
    {
        const int CardReader = 16, Printer = 18, Tape = 3;

        static List<string> PrintedLines(string text) =>
            text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        [Fact]
        public void ProgramPRunsToTheBookTableWithTheNativeTime()
        {
            var s = Load(File.ReadAllText(Example("primes.mixal")));
            var st = s.Run(maxSteps: int.MaxValue);
            Assert.Equal("halted", st.Stop);
            Assert.Equal(190899, st.Time);                // the native engine, 2026-12-11 (not a book value)
            Assert.Equal(71678, st.Steps);
            Assert.StartsWith("\f", st.Output[Printer]);  // Program P starts with IOC 0(OUTDEV): a new page
            var lines = PrintedLines(st.Output[Printer].TrimStart('\f')).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            Assert.Equal("FIRST FIVE HUNDRED PRIMES", lines[0]);
            Assert.Equal("0229 0541 0863 1223 1583 1987 2357 2741 3181 3571", Regex.Replace(lines.Last(), " +", " "));
        }

        [Fact]
        public void ProgramMCountsPerLineAreTheBooks()
        {
            // The driver of ExampleTests.ProgramMHasTheProfileAndTheTimeTheBookGives, verbatim.
            string driver = "\n ORIG 1001\n CON 5\n CON 4\n CON 3\n CON 2\n CON 1\n ORIG 3500\nDRIVE ENT1 5\n JMP MAXIMUM\n HLT\n END DRIVE\n";
            var s = new TestSession();
            var asm = s.Assemble(File.ReadAllText(Example("maximum.mixal")) + driver);
            Assert.True(asm.Ok);
            s.Reset();
            var st = s.Run();
            Assert.Equal("halted", st.Stop);
            int n = 5, A = 4;
            // Locations 3000-3009 (the book's lines 03-12, p.145), found through the listing, not by line number.
            var lineAt = asm.Lines.Where(l => l.Executable).ToDictionary(l => l.Addresses[0], l => l.Line);
            var counts = Enumerable.Range(3000, 10).Select(a => st.Counts.Single(c => c.Line == lineAt[a])).ToList();
            Assert.Equal(new long[] { 1, 1, 1, n - 1, n - 1, A + 1, A + 1, n, n, 1 }, counts.Select(c => c.Count));
            Assert.Equal(5 + 5 * n + 3 * A, counts.Sum(c => c.Units));   // (5 + 5n + 3A)u, p.146
        }

        [Fact]
        public void ABudgetStopIsResumable()
        {
            var s = Load("L JMP L\n END L\n");
            Assert.Equal("budget", s.Run(1000).Stop);
            Assert.Equal(2000, s.Run(1000).Time);
        }

        [Fact]
        public void PausingForTheTerminalCostsNothing()
        {
            var src = " IN 2000(19)\n HLT\n END 0\n";
            var a = Load(src);
            Assert.Equal("waitingForInput", a.Run().Stop);
            a.Input("AB");
            var ta = a.Run().Time;
            var b = Load(src);
            b.Input("AB");
            var tb = b.Run().Time;
            Assert.Equal(tb, ta);
        }

        [Fact]
        public void BreakpointsAreByLineAndSkipLinesWithoutCode()
        {
            var s = Load("* c\n NOP\n NOP\n HLT\n END 0\n");
            Assert.Equal(new[] { 3 }, s.Breakpoints(1, 3));        // line 1 is a comment
            Assert.Equal("breakpoint", s.Run().Stop);
            Assert.Equal(3, s.State().Line);
            Assert.Equal("halted", s.Run().Stop);                  // continues from the breakpoint
        }

        [Fact]
        public void RunToEndIgnoresBreakpointsAndKeepsThem()
        {
            var s = Load(" NOP\n NOP\n HLT\n END 0\n");
            s.Breakpoints(2);
            Assert.Equal("halted", s.Run(stopAtBreakpoints: false).Stop);
            s.Reset();
            var st = s.Run();
            Assert.Equal("breakpoint", st.Stop);                   // the breakpoint survived the run that ignored it
            Assert.Equal(2, st.Line);
        }

        [Fact]
        public void BreakpointsSurviveAssemblingAgainOnlyOnLinesThatStillHoldCode()
        {
            var s = Load(" NOP\n NOP\n HLT\n END 0\n");
            s.Breakpoints(2, 3);
            s.Assemble(" NOP\nX EQU 1\n HLT\n END 0\n");
            var st = s.Run();                                      // line 2 lost its code; line 3 kept its breakpoint
            Assert.Equal("breakpoint", st.Stop);
            Assert.Equal(3, st.Line);
            Assert.Equal(new[] { 3 }, s.Breakpoints(2, 3));
        }

        [Fact]
        public void AStepThatHitsNothingReportsBudget() =>
            Assert.Equal("budget", Load(" NOP\n HLT\n END 0\n").Step().Stop);   // the page shows "budget" after a step as paused

        [Fact]
        public void AStepOntoABreakpointIsNotAStop()
        {
            var s = Load(" NOP\n NOP\n HLT\n END 0\n");
            s.Breakpoints(2);
            var st = s.Step();
            Assert.Equal("budget", st.Stop);
            Assert.Equal(2, st.Line);
        }

        [Fact]
        public void StopKeepsTheStateAndRunGoesOn()
        {
            var s = Load("L JMP L\n END L\n");
            s.Run(1000);
            var stopped = s.Stop();
            Assert.Equal("stopped", stopped.Stop);
            Assert.Equal(1000, stopped.Time);
            Assert.Equal("budget", s.Run(1000).Stop);
            Assert.Equal(2000, s.State().Time);
        }

        [Fact]
        public void OutputIsSentOnce()
        {
            var s = Load(" OUT 2000(18)\n HLT\n END 0\n");
            var first = s.Run();
            Assert.Equal(new string(' ', 120), PrintedLines(first.Output[Printer])[0]);
            Assert.False(s.State().Output.ContainsKey(Printer));
        }

        [Fact]
        public void ResetGivesTheSameRunTwice()
        {
            var s = Load(File.ReadAllText(Example("primes.mixal")));
            var a = s.Run();
            s.Reset();
            var b = s.Run();
            Assert.Equal(a.Time, b.Time);
            Assert.Equal(a.Counts, b.Counts);
            Assert.Equal(a.Output[Printer], b.Output[Printer]);
        }

        [Fact]
        public void TheDeckFeedsTheCardReader()
        {
            var deck = File.ReadAllText(Example("perms-input.deck"));
            var s = Load(File.ReadAllText(Example("perms.mixal")), new Dictionary<int, string> { [CardReader] = deck });
            var st = s.Run();
            Assert.Equal("halted", st.Stop);
            var lines = PrintedLines(st.Output[Printer]).Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            Assert.Equal("    (    A    D    G)        (    C    E    B)", lines.Last());   // as ExampleTests expects
        }

        [Fact]
        public void OutOfCardsIsAFaultAtTheIn()
        {
            var st = Load(" IN 2000(16)\n HLT\n END 0\n").Run();
            Assert.Equal("fault", st.Stop);
            Assert.Equal("CARD_READER: no more cards", st.StopMessage);
            Assert.Equal(1, st.Line);
            Assert.Contains("CARD_READER: no more cards", st.Messages);
        }

        [Fact]
        public void MemoryRowsShowTheWordAndItsInstruction()
        {
            var s = Load(" LDA 2000,1(1:3)\n HLT\n END 0\n");
            var rows = s.Memory(0, 2);
            Assert.Equal(new[] { 0, 1 }, rows.Select(r => r.Location));
            Assert.Equal("LDA 2000,1(1:3)", rows[0].Disassembly);
            Assert.Equal("+", rows[0].Sign);
            Assert.Equal(new[] { 31, 16, 1, 11, 8 }, rows[0].Bytes);   // 2000 = 31 * 64 + 16
            Assert.Equal("HLT 0", rows[1].Disassembly);
            Assert.Single(s.Memory(3999, 10));
        }

        [Fact]
        public void ATapeDumpShowsTheWordsWritten()
        {
            var s = Load(" ENTA 7\n STA 2000\n OUT 2000(3)\n HLT\n END 0\n");
            s.Run();
            var words = s.Dump(Tape);
            Assert.Equal(100, words.Length);
            Assert.Equal(7, words[0].Value);
        }

        [Fact]
        public void ResetEmptiesTheTapes()
        {
            var s = Load(" OUT 2000(3)\n HLT\n END 0\n");
            s.Run();
            s.Reset();
            Assert.Empty(s.Dump(Tape));
        }

        [Fact]
        public void RunningBeforeAssemblingIsAnError()
        {
            var r = new TestSession().Send(new Request(0, "run"));
            Assert.False(r.Ok);
            Assert.Contains("assemble", r.Error);
        }
    }
}
