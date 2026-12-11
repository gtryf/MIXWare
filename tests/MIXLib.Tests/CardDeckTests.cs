using System.IO;
using System.Linq;
using MIXAsm;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>The GO button and the card loader of TAOCP Vol. 1, section 1.3.1, exercise 26.</summary>
    public class CardDeckTests
    {
        const int CardReader = 16;

        [Fact]
        public void TheGoButtonReadsOneCardIntoZeroToFifteenAndJumpsToZero()
        {
            // "   BE" is the word + 0 0 0 2 5, HLT.
            var m = new MIXMachine();
            m.RedirectDevice(CardReader, new MemoryStream(System.Text.Encoding.ASCII.GetBytes("   BEAAAAA" + new string(' ', 70) + "\n")));
            m.J.Value = 99;
            m.LoadDeck();
            Assert.Equal(Word(1, 0, 0, 0, 2, 5).ToString(), m.Memory[0].ToString());
            Assert.Equal(Word(1, 1, 1, 1, 1, 1).ToString(), m.Memory[1].ToString());
            Assert.Equal(1, m.PC);
            Assert.Equal(0, m.J.Value);
        }

        // With no first card the GO button cannot start a program: the machine stays stopped.
        [Fact]
        public void TheGoButtonWithNoDeckStopsWithoutRunning()
        {
            var m = new MIXMachine();
            var log = new StringWriter();
            m.Messages = log;
            m.Memory[0] = Word(1, 0, 0, 0, 2, 5);   // HLT, which must not run
            m.LoadDeck();
            Assert.False(m.Running);
            Assert.Equal(StopReason.Fault, m.LastStop);
            Assert.Equal("CARD_READER: no more cards", m.LastStopMessage);
            Assert.Contains("CARD_READER: no more cards", log.ToString());
            Assert.Equal(0, m.ExecutionTime);
            Assert.Equal(0, m.ExecutionCounts[0]);
            Assert.Equal(0, m.PC);
        }

        static MemoryStream HaltCard() =>
            new MemoryStream(System.Text.Encoding.ASCII.GetBytes("   BE" + new string(' ', 75) + "\n"));

        // GO is a fresh start: the time and profile are those of the run it makes, not added to an earlier one.
        [Fact]
        public void TheGoButtonCountsOnlyTheRunItMakes()
        {
            var fresh = new MIXMachine { Messages = new StringWriter() };
            fresh.RedirectDevice(CardReader, HaltCard());
            fresh.LoadDeck();

            var m = new MIXMachine { Messages = new StringWriter() };
            m.Memory[0] = Word(1, 0, 0, 0, 0, 0);   // NOP
            m.Memory[1] = Word(1, 0, 0, 0, 2, 5);   // HLT
            Assert.Equal(StopReason.Halted, m.Run());
            Assert.Equal(2, m.ExecutionTime);

            m.RedirectDevice(CardReader, HaltCard());
            m.LoadDeck();
            Assert.Equal(StopReason.Halted, m.LastStop);
            Assert.True(m.ExecutionTime > 0);
            Assert.Equal(fresh.ExecutionTime, m.ExecutionTime);
            Assert.Equal(1, m.ExecutionCounts[0]);
        }

        [Fact]
        public void TheGoButtonWithAnEmptyDeckStopsWithoutRunning()
        {
            var m = new MIXMachine();
            m.Messages = new StringWriter();
            m.RedirectDevice(CardReader, new MemoryStream());
            m.Memory[0] = Word(1, 0, 0, 0, 2, 5);
            m.LoadDeck();
            Assert.False(m.Running);
            Assert.Equal(StopReason.Fault, m.LastStop);
            Assert.Equal("CARD_READER: no more cards", m.LastStopMessage);
            Assert.Equal(0, m.ExecutionCounts[0]);
            Assert.Equal(0, m.PC);
        }

        [Fact]
        public void TheCardLoaderLoadsEveryWordWithItsSign()
        {
            // Negative numbers end in each digit, so every overpunched character is used;
            // the gap at 1020 starts a new information card.
            string source = string.Join("\n",
                "         ORIG 1000",
                "START    HLT",
                "         CON  -1", "         CON  -12", "         CON  -123", "         CON  -1234",
                "         CON  -12345", "         CON  -123456", "         CON  -1234567", "         CON  -12345678",
                "         CON  -123456789", "         CON  -1073741820", "         CON  -0", "         CON  1073741823",
                "         ORIG 1020",
                "         CON  7",
                "         END  START", "");

            string dir = Path.Combine(Path.GetTempPath(), "mixdeck-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string src = Path.Combine(dir, "t.mixal"), deck = Path.Combine(dir, "t.deck");
                File.WriteAllText(src, source);
                var asm = new MIXAssembler(src, deck, Format.Card);
                asm.Assemble();
                Assert.Empty(asm.Errors);

                var m = new MIXMachine();
                using (var cards = File.OpenRead(deck))
                {
                    m.RedirectDevice(CardReader, cards);
                    m.LoadDeck();
                }

                Assert.Equal(1001, m.PC);
                foreach (var cell in Assemble(source).Assembly)
                    Assert.True(cell.Contents.ToString() == m.Memory[cell.Location].ToString(),
                        $"location {cell.Location}: {m.Memory[cell.Location]} instead of {cell.Contents}");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void TheLoaderCardsUseOnlyCharactersEveryCardReaderCanRead()
        {
            // Exercise 26 (iv): no character for bytes 20, 21 or 48 and up.
            string dir = Path.Combine(Path.GetTempPath(), "mixdeck-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string src = Path.Combine(dir, "t.mixal"), deck = Path.Combine(dir, "t.deck");
                File.WriteAllText(src, "         ORIG 1000\nSTART    HLT\n         END  START\n");
                new MIXAssembler(src, deck, Format.Card).Assemble();
                var loader = File.ReadAllLines(deck).Take(2).SelectMany(l => l.TrimStart('﻿'));
                Assert.All(loader, ch =>
                {
                    Assert.True(MIXMachine.CHAR_TABLE.ContainsKey(ch), $"'{ch}' is not a MIX character");
                    int code = MIXMachine.CHAR_TABLE[ch];
                    Assert.True(code != 20 && code != 21 && code < 48, $"'{ch}' (code {code}) cannot be punched on every card");
                });
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
