using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MIXLib
{
    /*
     * The binary program format. Integers are 32-bit little-endian.
     *
     *   "MIXB", then one byte holding the format version
     *   start address (word)
     *   number of memory cells, then for each: location, contents (word)
     *   number of symbols, then for each: name, value (word)
     *
     * A word keeps its magnitude in bits 0-29 and its sign in bit 30,
     * so that -0 and +0 stay distinct. Names are length-prefixed UTF-8.
     */
    public class BinaryImage
    {
        private static readonly byte[] MAGIC = Encoding.ASCII.GetBytes("MIXB");
        private const byte VERSION = 1;
        private const int SIGN_BIT = 1 << 30;
        private const int MEMORY_SIZE = 4000;

        public MIXWord StartLocation { get; set; }
        public List<MemoryCell> Cells { get; set; }
        public Dictionary<string, MIXWord> Symbols { get; set; }

        public void Write(Stream stream)
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(MAGIC);
                writer.Write(VERSION);
                WriteWord(writer, StartLocation);

                writer.Write(Cells.Count);
                foreach (var cell in Cells)
                {
                    writer.Write(cell.Location);
                    WriteWord(writer, cell.Contents);
                }

                writer.Write(Symbols.Count);
                foreach (var symbol in Symbols)
                {
                    writer.Write(symbol.Key);
                    WriteWord(writer, symbol.Value);
                }
            }
        }

        public static BinaryImage Read(Stream stream)
        {
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                try
                {
                    if (!reader.ReadBytes(MAGIC.Length).SequenceEqual(MAGIC))
                        throw new InvalidDataException("Not a MIX binary file. Files made by older versions must be assembled again.");

                    byte version = reader.ReadByte();
                    if (version != VERSION)
                        throw new InvalidDataException($"Unsupported binary format version: {version}.");

                    var image = new BinaryImage
                    {
                        StartLocation = ReadWord(reader),
                        Cells = new List<MemoryCell>(),
                        Symbols = new Dictionary<string, MIXWord>()
                    };

                    if (image.StartLocation.Value < 0 || image.StartLocation.Value >= MEMORY_SIZE)
                        throw new InvalidDataException($"Start location out of memory: {image.StartLocation.Value}.");

                    for (int i = ReadCount(reader); i > 0; i--)
                    {
                        int location = reader.ReadInt32();
                        if (location < 0 || location >= MEMORY_SIZE)
                            throw new InvalidDataException($"Location out of memory: {location}.");
                        image.Cells.Add(new MemoryCell { Location = location, Contents = ReadWord(reader) });
                    }

                    for (int i = ReadCount(reader); i > 0; i--)
                    {
                        string name = reader.ReadString();
                        image.Symbols[name] = ReadWord(reader);
                    }

                    return image;
                }
                catch (EndOfStreamException)
                {
                    throw new InvalidDataException("The binary file is truncated.");
                }
                catch (IOException)
                {
                    throw new InvalidDataException("The binary file is malformed or cannot be read.");
                }
                catch (FormatException)
                {
                    throw new InvalidDataException("The binary file has a malformed symbol name.");
                }
            }
        }

        private static int ReadCount(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0)
                throw new InvalidDataException($"The binary file has a negative count: {count}.");
            return count;
        }

        private static void WriteWord(BinaryWriter writer, MIXWord word)
            => writer.Write(word.UnsignedValue | (word.Sign == Sign.Negative ? SIGN_BIT : 0));

        private static MIXWord ReadWord(BinaryReader reader)
        {
            int data = reader.ReadInt32();
            return new MIXWord((data & SIGN_BIT) != 0 ? Sign.Negative : Sign.Positive, data & MIXWord.MaxValue);
        }
    }
}
