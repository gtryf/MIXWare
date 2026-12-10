using System.Collections.Generic;
using System.IO;
using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    /// <summary>The versioned binary format that replaces BinaryFormatter.</summary>
    public class BinaryImageTests
    {
        static MemoryStream Image(int start)
        {
            var stream = new MemoryStream();
            new BinaryImage
            {
                StartLocation = Number(start < 0 ? -1 : 1, System.Math.Abs(start)),
                Cells = new List<MemoryCell>(),
                Symbols = new Dictionary<string, MIXWord>()
            }.Write(stream);
            stream.Position = 0;
            return stream;
        }

        // A symbol name whose length prefix is malformed is a load error like any other.
        [Theory]
        [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF })]   // never ends
        [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x0F })]   // -1
        public void AMalformedSymbolNameLengthIsALoadError(byte[] length)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("MIXB"));
                writer.Write((byte)1);
                writer.Write(0);                                   // start location
                writer.Write(0);                                   // no cells
                writer.Write(1);                                   // one symbol
                writer.Write(length);
            }
            stream.Position = 0;
            Assert.Throws<InvalidDataException>(() => BinaryImage.Read(stream));
        }

        // A negative count of cells or symbols is malformed, not an empty list.
        [Theory]
        [InlineData(-1, 0)]
        [InlineData(0, -1)]
        public void ANegativeCountIsALoadError(int cells, int symbols)
        {
            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("MIXB"));
                writer.Write((byte)1);
                writer.Write(0);
                writer.Write(cells);
                if (cells >= 0)
                    writer.Write(symbols);
            }
            stream.Position = 0;
            Assert.Throws<InvalidDataException>(() => BinaryImage.Read(stream));
        }

        [Fact]
        public void AStartLocationInMemoryIsRead() =>
            Assert.Equal(3999, BinaryImage.Read(Image(3999)).StartLocation.Value);

        [Theory]
        [InlineData(-1)]
        [InlineData(4000)]
        public void AStartLocationOutsideMemoryIsRefused(int start) =>
            Assert.Throws<InvalidDataException>(() => BinaryImage.Read(Image(start)));
    }
}
