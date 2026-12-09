using System;
using System.Linq;

namespace MIXLib.Parser
{
    /// <summary>
    /// MIXAL punched on cards (TAOCP Vol. 1, section 1.3.2, p.152): LOC in columns 1-10,
    /// OP in 12-15, ADDRESS from column 17 to the first blank, then remarks. With ALF the
    /// data is always columns 17-21. A card with * in column 1 is a comment.
    /// The parser reads the terminal format, so each card is turned into it.
    /// </summary>
    public static class CardFormat
    {
        public static string Convert(string source) =>
            string.Join("\n", source.Replace("\r\n", "\n").Split('\n').Select(ToTerminal));

        public static string ToTerminal(string card)
        {
            if (card.Length == 0 || card[0] == '*')
                return card;

            string c = card.PadRight(80);
            string loc = c.Substring(0, 10).Trim();
            string op = c.Substring(11, 4).Trim();
            if (op.Length == 0)
                return loc;

            if (op == "ALF")
                return loc + " ALF  " + c.Substring(16, 5);

            int end = c.IndexOf(' ', 16);
            string address = end < 0 ? c.Substring(16) : c.Substring(16, end - 16);
            return loc + " " + op + (address.Length > 0 ? " " + address : "");
        }
    }
}
