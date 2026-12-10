using MIXLib;
using Xunit;
using static MIXLib.Tests.Mix;

namespace MIXLib.Tests
{
    public class MIXWordTests
    {
        [Theory]
        [InlineData("-0", -1, 0)]
        [InlineData("+0", 1, 0)]
        [InlineData("0", 1, 0)]
        [InlineData("-5", -1, 5)]
        [InlineData("1073741823", 1, 1073741823)]
        public void ParseKeepsTheSign(string text, int sign, int magnitude)
        {
            Assert.True(MIXWord.TryParse(text, out var w));
            Assert.Equal(Number(sign, magnitude).ToString(), w.ToString());
        }

        [Theory]
        [InlineData("")]
        [InlineData("-")]
        [InlineData("x")]
        [InlineData("1073741824")]
        [InlineData("--1")]
        public void ParseRejectsWhatIsNotAWord(string text) =>
            Assert.False(MIXWord.TryParse(text, out _));
    }
}
