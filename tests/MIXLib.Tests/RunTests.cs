using System.IO;
using System.Linq;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    public class RunTests
    {
        [Fact] public void ABudgetStopsAnEndlessLoopAndCanBeResumed() {
            var m = Run(" JMP 0", x => x.Messages = new StringWriter(), steps: 0);
            Assert.Equal(StopReason.Budget, m.Run(1000));
            Assert.True(m.Running);
            Assert.Equal(1000, m.ExecutionTime);
            Assert.Equal(StopReason.Budget, m.Run(500));
            Assert.Equal(1500, m.ExecutionTime);               // accumulates across runs
        }
        [Fact] public void RunReturnsHaltedAtHlt() {
            var m = Run(" NOP\n HLT", x => x.Messages = new StringWriter(), steps: 0);
            Assert.Equal(StopReason.Halted, m.Run());
            Assert.Equal(2, m.ExecutionTime);
        }
        [Fact] public void ResetStatisticsZeroesTheTime() {
            var m = Run(" NOP\n HLT", x => x.Messages = new StringWriter(), steps: 0);
            m.Run(); m.ResetStatistics();
            Assert.Equal(0, m.ExecutionTime);
        }
        [Fact] public void RunningDoesNotChangeTheAssembledImage() {
            var p = Assemble(" ORIG 100\nEXIT JMP *\n ORIG 0\nSTART STJ EXIT\n HLT\n END START\n");
            var m = new MIXMachine { Messages = new StringWriter() };
            m.LoadImage(p.Assembly.ToList()); m.PC = p.StartLoc.Value; m.J.Value = 77; m.Run();
            Assert.Equal(77, m.Memory[100][0, 2]);
            Assert.Equal(100, p.Assembly.First(c => c.Location == 100).Contents[0, 2]);  // JMP * still points at itself
        }
        [Fact] public void RunStartedOnABreakpointExecutesItAndGoesOn() {
            var m = Run(" NOP\n NOP\n HLT", x => x.Messages = new StringWriter(), steps: 0);
            m.AddBreakpoint(1);
            Assert.Equal(StopReason.Breakpoint, m.Run());
            Assert.Equal(1, m.PC);
            Assert.Equal(StopReason.Halted, m.Run());
        }
    }
}
