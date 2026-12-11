using System;
using System.IO;
using System.Linq;
using System.Text;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>Input and output (TAOCP Vol. 1, section 1.3.1): tapes, disks and the character devices.</summary>
    public class DeviceTests
    {
        const int IOC = 35, IN = 36, OUT = 37;
        const int Tape = 3, Disk = 8, CardReader = 16, Terminal = 19, PaperTape = 20;

        readonly MIXMachine m = new MIXMachine();

        void Fill(int at, int seed)
        {
            for (int i = 0; i < 100; i++)
                m.Memory[at + i] = new MIXWord(i % 2 == 1 ? Sign.Negative : Sign.Positive, i == 1 ? 0 : seed + i);
        }

        bool Same(int a, int b) => Enumerable.Range(0, 100).All(i =>
            m.Memory[a + i].Sign == m.Memory[b + i].Sign && m.Memory[a + i].UnsignedValue == m.Memory[b + i].UnsignedValue);

        int Value(int a) => m.Memory[a].UnsignedValue;

        static int Chars(params int[] codes) => codes.Select((c, i) => c << (6 * (4 - i))).Sum();

        void Ioc(int n, int unit) => Execute(m, IOC, Math.Abs(n), unit, n < 0 ? -1 : 1);

        [Fact]
        public void EveryUnitIsInstalled()
        {
            for (int unit = 0; unit <= 20; unit++)
                Assert.NotEqual("NOT INSTALLED", m.GetDeviceInfo(unit));
        }

        [Fact]
        public void TapeKeepsSignsAndMinusZero()
        {
            Fill(1000, 7);
            Execute(m, OUT, 1000, Tape);
            Ioc(-1, Tape);
            Execute(m, IN, 2000, Tape);
            Assert.True(Same(1000, 2000));
        }

        // A read past what was written yields a block of +0 and still moves the tape on by a block.
        [Fact]
        public void ReadingBeyondTheWrittenPartMovesTheTapeOnABlock()
        {
            Execute(m, IN, 2000, Tape);
            Fill(1000, 7);
            Execute(m, OUT, 1000, Tape);
            Ioc(0, Tape);
            Execute(m, IN, 2100, Tape);
            Assert.All(Enumerable.Range(0, 100), i => Assert.Equal(0, Value(2100 + i)));
            Execute(m, IN, 2200, Tape);
            Assert.True(Same(1000, 2200));
        }

        sealed class ForwardOnlyStream : MemoryStream
        {
            public override bool CanSeek => false;
        }

        // A block that could not be read again after a stop would be lost, and tapes and disks seek anyway.
        [Theory]
        [InlineData(Tape)]
        [InlineData(Disk)]
        public void ATapeOrDiskRefusesAStoreThatCannotSeek(int unit)
        {
            var before = m.GetDeviceInfo(unit);
            Assert.Throws<ArgumentException>(() => m.RedirectDevice(unit, new ForwardOnlyStream()));
            Assert.Equal(before, m.GetDeviceInfo(unit));
        }

        // A tape that holds anything but MIX words stops the machine and leaves memory as it was.
        [Fact]
        public void ATapeHoldingOtherBytesStopsTheMachine()
        {
            m.RedirectDevice(Tape, new MemoryStream(Enumerable.Repeat((byte)0xFF, 600).ToArray()));
            m.Memory[2000] = Number(1, 77);
            m.Memory[3999] = Word(1, 31, 40, 0, Tape, IN);   // IN 2000(3)
            m.PC = 3999;
            m.Running = true;
            m.Step();
            Assert.False(m.Running);
            Assert.Equal(77, Value(2000));
            Assert.Equal(3999, m.PC);
            Assert.Equal(StopReason.Fault, m.LastStop);
        }

        // The tape does not move on past a block it could not read: the IN, run again, reads that block.
        [Fact]
        public void AnUnreadableBlockLeavesTheTapeWhereItWas()
        {
            m.Messages = new StringWriter();
            byte[] second = Enumerable.Range(0, 600).Select(i => (byte)(i % 6 == 5 ? 9 : 0)).ToArray();
            byte[] tape = Enumerable.Repeat((byte)0xFF, 600).Concat(second).ToArray();
            m.RedirectDevice(Tape, new MemoryStream(tape));
            Execute(m, IN, 2000, Tape);
            Assert.Equal("TAPE: the block holds bytes that are not a MIX word.", m.LastStopMessage);
            Assert.Equal(0, m.ExecutionTime);

            Array.Clear(tape, 0, 600);
            m.Step();
            Assert.Equal(1, m.ExecutionTime);
            Assert.Equal(0, Value(2000));
        }

        [Fact]
        public void TapeReadsOneBlockAtATime()
        {
            Fill(1000, 7); Fill(1100, 500000000);
            Execute(m, OUT, 1000, Tape); Execute(m, OUT, 1100, Tape);
            Ioc(0, Tape);
            Execute(m, IN, 2000, Tape); Execute(m, IN, 2100, Tape);
            Assert.True(Same(1000, 2000));
            Assert.True(Same(1100, 2100));
        }

        [Fact]
        public void TapeSkipsForwardAndBack()
        {
            Fill(1000, 7); Fill(1100, 500000000);
            Execute(m, OUT, 1000, Tape); Execute(m, OUT, 1100, Tape);

            Ioc(-9, Tape);
            Execute(m, IN, 2000, Tape);
            Assert.True(Same(1000, 2000), "skipping back stops at the beginning");

            Ioc(0, Tape); Ioc(1, Tape);
            Execute(m, IN, 2100, Tape);
            Assert.True(Same(1100, 2100), "skipping forward");
        }

        [Fact]
        public void TapePastTheEndReadsPlusZero()
        {
            Fill(2000, 9);
            Execute(m, IN, 2000, Tape);
            Assert.All(Enumerable.Range(2000, 100), a =>
            {
                Assert.Equal(0, Value(a));
                Assert.Equal(Sign.Positive, m.Memory[a].Sign);
            });
        }

        [Fact]
        public void DiskBlocksAreAddressedByRegisterX()
        {
            Fill(1000, 7); Fill(1100, 500000000);
            m.X.Value = 0; Execute(m, OUT, 1000, Disk);
            m.X.Value = 1; Execute(m, OUT, 1100, Disk);
            m.X.Value = 0; Execute(m, IN, 2000, Disk);
            m.X.Value = 1; Execute(m, IN, 2100, Disk);
            Assert.True(Same(1000, 2000));
            Assert.True(Same(1100, 2100));
        }

        // A disk that holds two blocks: the first of +0 words, the second of +1 words.
        MemoryStream TwoBlockDisk()
        {
            byte[] blocks = Enumerable.Range(0, 1200).Select(i => (byte)(i >= 600 && i % 6 == 5 ? 1 : 0)).ToArray();
            var disk = new MemoryStream();
            disk.Write(blocks, 0, blocks.Length);
            disk.Position = 600;
            m.RedirectDevice(Disk, disk);
            return disk;
        }

        // LDX 3000 loads the block number, then the I/O word at 1 runs against it.
        void BlockThenIo(int block, MIXWord io)
        {
            m.Messages = new StringWriter();
            m.Memory[3000] = Number(block < 0 ? -1 : 1, Math.Abs(block));
            m.Memory[0] = Word(1, 46, 56, 0, 5, 15);   // LDX 3000
            m.Memory[1] = io;
            m.Memory[2] = Word(1, 0, 0, 0, 2, 5);      // HLT
        }

        void AssertStoppedAtTheIo(int block)
        {
            Assert.False(m.Running);
            Assert.Equal(StopReason.Fault, m.LastStop);
            Assert.Equal(string.Format("DISK: there is no block {0}.", block), m.LastStopMessage);
            Assert.Equal(1, m.PC);
            Assert.Equal(2, m.ExecutionTime);           // only the LDX
            Assert.Equal(0, m.ExecutionCounts[1]);
            Assert.Equal(0, m.ExecutionUnits[1]);
        }

        [Theory]
        [InlineData(4096)]
        [InlineData(-1)]
        public void ReadingABlockPastTheDiskStopsAtTheIn(int block)
        {
            var disk = TwoBlockDisk();
            byte[] before = disk.ToArray();
            Fill(2000, 7);
            Fill(2100, 7);
            BlockThenIo(block, Word(1, 31, 16, 0, Disk, IN));   // IN 2000(8)
            Assert.Equal(StopReason.Fault, m.Run());
            AssertStoppedAtTheIo(block);
            Assert.True(Same(2000, 2100));
            Assert.Equal(before, disk.ToArray());
            Assert.Equal(600, disk.Position);
        }

        [Theory]
        [InlineData(4096)]
        [InlineData(-1)]
        public void WritingABlockPastTheDiskStopsAtTheOut(int block)
        {
            var disk = TwoBlockDisk();
            byte[] before = disk.ToArray();
            Fill(1000, 7);
            BlockThenIo(block, Word(1, 15, 40, 0, Disk, OUT));  // OUT 1000(8)
            Assert.Equal(StopReason.Fault, m.Run());
            AssertStoppedAtTheIo(block);
            Assert.Equal(before, disk.ToArray());
            Assert.Equal(1200, disk.Length);
            Assert.Equal(600, disk.Position);
        }

        [Fact]
        public void SeekingABlockPastTheDiskStopsAtTheIoc()
        {
            var disk = TwoBlockDisk();
            BlockThenIo(4096, Word(1, 0, 0, 0, Disk, IOC));     // IOC 0(8)
            Assert.Equal(StopReason.Fault, m.Run());
            AssertStoppedAtTheIo(4096);
            Assert.Equal(600, disk.Position);
        }

        // The highest block is still on the disk.
        [Fact]
        public void TheLastBlockOfTheDiskCanBeWrittenAndRead()
        {
            Fill(1000, 7);
            m.X.Value = 4095; Execute(m, OUT, 1000, Disk);
            m.X.Value = 4095; Execute(m, IN, 2000, Disk);
            Assert.Equal(4000, m.PC);                   // the IN at 3999 took effect
            Assert.True(Same(1000, 2000));
        }

        void Deck(string text) => m.RedirectDevice(CardReader, new MemoryStream(Encoding.UTF8.GetBytes(text)));

        [Fact]
        public void ALongCardIsCutAtEightyColumns()
        {
            Deck(new string('A', 95) + "\n");
            m.Memory[1016].Value = 5;
            Execute(m, IN, 1000, CardReader);
            Assert.NotEqual(0, Value(1015));
            Assert.Equal(5, Value(1016));
        }

        [Fact]
        public void AShortCardIsPaddedWithBlanks()
        {
            Deck("AB\n");
            Execute(m, IN, 1000, CardReader);
            Assert.Equal(Chars(1, 2, 0, 0, 0), Value(1000));
        }

        [Fact]
        public void AnUnknownCharacterIsReadAsABlank()
        {
            Deck("A#A\n");
            Execute(m, IN, 1000, CardReader);
            Assert.Equal(Chars(1, 0, 1, 0, 0), Value(1000));
        }

        [Fact]
        public void LowerCaseIsReadAsUpperCase()
        {
            Deck("ab\n");
            Execute(m, IN, 1000, CardReader);
            Assert.Equal(Chars(1, 2, 0, 0, 0), Value(1000));
        }

        [Fact]
        public void ReadingPastTheLastCardStopsAtTheIn()
        {
            m.Messages = new StringWriter();
            m.RedirectDevice(CardReader, new MemoryStream(Encoding.ASCII.GetBytes("A\n")));
            m.Memory[0] = Word(1, 31, 16, 0, CardReader, IN);   // IN 2000(16)
            m.Memory[1] = Word(1, 31, 16, 0, CardReader, IN);   // again: no card left
            m.Memory[2] = Word(1, 0, 0, 0, 2, 5);
            Assert.Equal(StopReason.Fault, m.Run());
            Assert.Equal(1, m.PC);
            Assert.Equal("CARD_READER: no more cards", m.LastStopMessage);
            Assert.Equal(1, m.ExecutionTime);                   // only the first IN
            Assert.Equal(0, m.ExecutionCounts[1]);
        }

        [Fact]
        public void AnInWithNoDeckStopsAtTheIn()
        {
            m.Messages = new StringWriter();
            m.Memory[0] = Word(1, 31, 16, 0, CardReader, IN);
            Assert.Equal(StopReason.Fault, m.Run());
            Assert.Equal(0, m.PC);
            Assert.Equal("CARD_READER: no more cards", m.LastStopMessage);
            Assert.Equal(0, m.ExecutionTime);
            Assert.Equal(0, m.ExecutionCounts[0]);
        }

        [Fact]
        public void PaperTapeWithNoStoreDoesNotThrow()
        {
            Execute(m, OUT, 1000, PaperTape);
            Execute(m, IN, 1000, PaperTape);
        }

        [Fact]
        public void PaperTapeReadsBackWhatWasWritten()
        {
            var file = Path.GetTempFileName();
            try
            {
                m.RedirectDevice(PaperTape, new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite));
                m.Memory[1100].Value = Chars(1, 2, 3, 4, 5);
                m.Memory[1200].Value = Chars(6, 7, 8, 9, 10);
                m.Memory[1300].Value = Chars(11, 12, 13, 14, 15);

                Execute(m, OUT, 1100, PaperTape); Execute(m, OUT, 1200, PaperTape);
                Ioc(0, PaperTape);
                Execute(m, IN, 2000, PaperTape); Execute(m, IN, 2100, PaperTape);
                Assert.Equal(Value(1100), Value(2000));
                Assert.Equal(Value(1200), Value(2100));

                // Writing after reading appends to the tape.
                Ioc(0, PaperTape);
                Execute(m, IN, 2000, PaperTape);
                Execute(m, OUT, 1300, PaperTape);
                Execute(m, IN, 2100, PaperTape); Execute(m, IN, 2200, PaperTape);
                Assert.Equal(Value(1200), Value(2100));
                Assert.Equal(Value(1300), Value(2200));
            }
            finally
            {
                m.RedirectDevice(PaperTape, null);
                File.Delete(file);
            }
        }

        [Fact]
        public void TheTerminalReadsOneLineAtATime()
        {
            m.TerminalReader = new StringReader("AB\nBA\n");
            Execute(m, IN, 2300, Terminal);
            Execute(m, IN, 2400, Terminal);
            Assert.Equal(Chars(1, 2, 0, 0, 0), Value(2300));
            Assert.Equal(Chars(2, 1, 0, 0, 0), Value(2400));
        }

        [Fact]
        public void TheTerminalWaitsForInputAndResumesWhereItStopped()
        {
            var log = new StringWriter(); m.Messages = log;
            m.Memory[0] = Word(1, 31, 16, 0, Terminal, IN);    // IN 2000(19)
            m.Memory[1] = Word(1, 0, 0, 0, 2, 5);              // HLT
            Assert.Equal(StopReason.WaitingForInput, m.Run());
            Assert.Equal(0, m.PC);
            Assert.Equal(0, m.ExecutionTime);
            Assert.Equal(0, m.ExecutionCounts[0]);
            Assert.Equal(0, m.ExecutionUnits[0]);
            Assert.Equal("TERMINAL: waiting for input", m.LastStopMessage);
            Assert.Contains("TERMINAL: waiting for input", log.ToString());

            m.SupplyTerminalLine("AB");
            Assert.Equal(StopReason.Halted, m.Run());
            Assert.Equal(Chars(1, 2, 0, 0, 0), Value(2000));
            Assert.Equal(1, m.ExecutionCounts[0]);
            Assert.Equal(1, m.ExecutionUnits[0]);
            Assert.Equal(2, m.ExecutionTime);                  // IN once + HLT, as if never paused
        }

        // A wait leaves the buffer as it was and the terminal ready, so the IN that resumes is the same IN.
        [Fact]
        public void AWaitingTerminalLeavesMemoryAndTheUnitAsTheyWere()
        {
            m.Messages = new StringWriter();
            m.Memory[2000] = Number(1, 77);
            m.Memory[0] = Word(1, 31, 16, 0, Terminal, IN);    // IN 2000(19)
            m.Memory[1] = Word(1, 0, 3, 0, Terminal, 38);      // JRED 3(19)
            m.Memory[2] = Word(1, 0, 0, 0, 2, 5);              // HLT
            m.Memory[3] = Word(1, 0, 0, 0, 2, 5);              // HLT
            Assert.Equal(StopReason.WaitingForInput, m.Run());
            Assert.Equal(77, Value(2000));
            m.SupplyTerminalLine("AB");
            Assert.Equal(StopReason.Halted, m.Run());
            Assert.Equal(4, m.PC);
        }

        // A breakpoint on the waiting IN does not hide why the machine stopped.
        [Fact]
        public void ABreakpointDoesNotRelabelAWait()
        {
            m.Messages = new StringWriter();
            m.Memory[0] = Word(1, 31, 16, 0, Terminal, IN);    // IN 2000(19)
            m.AddBreakpoint(0);
            Assert.Equal(StopReason.WaitingForInput, m.Run());
        }

        // An IN in the last word that waits stops at that word, not as a run past the end of memory.
        [Fact]
        public void AWaitInTheLastWordStopsAtThatWord()
        {
            m.Messages = new StringWriter();
            m.Running = true;
            Execute(m, IN, 2000, Terminal);
            Assert.Equal(StopReason.WaitingForInput, m.LastStop);
            Assert.Equal(3999, m.PC);
        }

        [Fact]
        public void QueuedLinesComeBeforeTheReader()
        {
            m.TerminalReader = new StringReader("BA\n");
            m.SupplyTerminalLine("AB");
            Execute(m, IN, 2300, Terminal);
            Execute(m, IN, 2400, Terminal);
            Assert.Equal(Chars(1, 2, 0, 0, 0), Value(2300));
            Assert.Equal(Chars(2, 1, 0, 0, 0), Value(2400));
        }

        [Fact]
        public void TheTerminalWaitsWhenItsReaderHasNoMoreLines()
        {
            m.Messages = new StringWriter();
            m.TerminalReader = new StringReader("");
            m.Memory[0] = Word(1, 31, 16, 0, Terminal, IN);    // IN 2000(19)
            Assert.Equal(StopReason.WaitingForInput, m.Run());
            Assert.Equal(0, m.PC);
        }

        [Fact]
        public void TheTerminalWritesToItsStoreNotToTheConsole()
        {
            var store = new MemoryStream(); m.RedirectDevice(Terminal, store);
            m.Memory[2000] = new MIXWord(Chars(1, 2, 0, 0, 0));
            m.Memory[0] = Word(1, 31, 16, 0, Terminal, OUT); m.Memory[1] = Word(1, 0, 0, 0, 2, 5);
            m.Run();
            Assert.StartsWith("AB", Encoding.ASCII.GetString(store.ToArray()));
        }

        // IOC 0 skips the printer to the top of the next page (section 1.3.1): a page eject, not a printed line.
        [Fact]
        public void IocZeroEjectsThePrinterPageWithAFormFeed()
        {
            var store = new MemoryStream(); m.RedirectDevice(18, store);
            Ioc(0, 18);
            Assert.Equal("\f", Encoding.ASCII.GetString(store.ToArray()));
        }

        [Fact]
        public void ThePrinterHasNoStoreUntilAHostGivesOne() =>
            Assert.Equal("NAME: LINE_PRINTER; BLOCK SIZE: 24; BACKING STORE: N/A", new MIXMachine().GetDeviceInfo(18));
    }
}
