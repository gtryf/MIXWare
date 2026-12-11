using System.IO;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    public class StopTests
    {
        [Fact] public void HaltStopsWithHalted() {
            var m = Run(" HLT", x => { x.Messages = new StringWriter(); x.Running = true; });
            Assert.Equal(StopReason.Halted, m.LastStop);
            Assert.Null(m.LastStopMessage);
        }
        [Fact] public void AnUndefinedInstructionStopsWithFaultAndItsMessage() {
            var log = new StringWriter();
            var m = new MIXMachine { Messages = log };
            m.Memory[0] = Word(1, 0, 0, 0, 9, 5);   // C = 5, F = 9: no such operation
            m.Running = true; m.Step();
            Assert.Equal(StopReason.Fault, m.LastStop);
            Assert.Contains("Undefined instruction at 0000", m.LastStopMessage);
            Assert.Contains(m.LastStopMessage, log.ToString());
        }
        [Fact] public void ABreakpointStopsWithBreakpoint() {
            var m = new MIXMachine { Messages = new StringWriter() };
            m.Memory[0] = Word(1, 0, 0, 0, 0, 0); m.Memory[1] = Word(1, 0, 0, 0, 2, 5); // NOP; HLT
            m.AddBreakpoint(1); m.Running = true; m.Step();
            Assert.Equal(StopReason.Breakpoint, m.LastStop);
        }
        [Fact] public void RunningPastTheLastLocationIsAFault() {
            var m = new MIXMachine { Messages = new StringWriter() };
            m.Memory[3999] = Word(1, 0, 0, 0, 0, 0); m.PC = 3999; m.Running = true; m.Step();
            Assert.Equal(StopReason.Fault, m.LastStop);
            Assert.Contains("Ran past location 3999", m.LastStopMessage);
        }
        [Fact] public void HaltInTheLastLocationIsHalted() {
            var m = new MIXMachine { Messages = new StringWriter() };
            m.Memory[3999] = Word(1, 0, 0, 0, 2, 5); m.PC = 3999; m.Running = true; m.Step();
            Assert.Equal(StopReason.Halted, m.LastStop);
        }
    }
}
