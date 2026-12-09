using System;
using System.IO;
using System.Linq;
using MIXLib;
using MIXLib.Parser;

namespace MIXLib.Tests
{
    /// <summary>Small helpers for building words, assembling source and stepping the machine.</summary>
    static class Mix
    {
        public static MIXWord Word(int sign, params int[] bytes)
        {
            var w = new MIXWord();
            for (byte i = 1; i < 6; i++)
                w[i] = bytes[i - 1];
            w.Sign = sign < 0 ? Sign.Negative : Sign.Positive;
            return w;
        }

        public static MIXWord Number(int sign, int magnitude) =>
            new MIXWord(sign < 0 ? Sign.Negative : Sign.Positive, magnitude);

        public static readonly string MinusZero = Number(-1, 0).ToString();
        public static readonly string PlusZero = Number(1, 0).ToString();

        public static Parser.Parser Assemble(string source)
        {
            var p = new Parser.Parser(new StringReader(source));
            p.ParseProgram();
            return p;
        }

        /// <summary>Assembles <paramref name="code"/> at location 0, applies <paramref name="setup"/> and executes <paramref name="steps"/> instructions.</summary>
        public static MIXMachine Run(string code, Action<MIXMachine> setup = null, int steps = 1)
        {
            var p = Assemble(code + "\n END 0\n");
            if (p.Errors.Any())
                throw new InvalidOperationException(string.Join("; ", p.Errors.Select(e => e.Text)));

            var m = new MIXMachine();
            setup?.Invoke(m);
            foreach (var cell in p.Assembly)
                m.Memory[cell.Location] = cell.Contents;
            for (int i = 0; i < steps; i++)
                m.Step();
            return m;
        }

        /// <summary>Executes one instruction word placed at location 3999.</summary>
        public static void Execute(MIXMachine m, int c, int address, int f, int sign = 1)
        {
            m.Memory[3999] = new MIXWord(sign < 0 ? Sign.Negative : Sign.Positive, address * 64 * 64 * 64 + f * 64 + c);
            m.PC = 3999;
            m.Step();
        }

        public static void Copy(MIXWord from, MIXWord to)
        {
            for (byte i = 0; i < 6; i++)
                to[i] = from[i];
        }

        public static string SignOf(MIXWord w) => w.Sign == Sign.Negative ? "-" : "+";
    }
}
