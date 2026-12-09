using System;
using System.Collections.Generic;
using System.Linq;

namespace MIXLib.Util
{
    public static class CommandLineHelper
    {
        public static Dictionary<string, string> SplitCommandLine(string commandLine, Dictionary<string, string> aliases)
		    => SplitCommandLine(commandLine, aliases, false);

        public static Dictionary<string, string> SplitCommandLine(string commandLine, Dictionary<string, string> aliases, bool noCase)
        {
            bool inQuotes = false;
            Dictionary<string, string> result = new Dictionary<string, string>();

            var argList = commandLine.Split(c =>
            {
                if (c == '\"')
                    inQuotes = !inQuotes;

                return !inQuotes && c == ' ';
            })
            .Select(arg => arg.Trim().TrimMatchingQuotes('\"'))
            .Where(arg => !string.IsNullOrEmpty(arg)).Skip(1);

            foreach (var a in argList)
            {
                // Anything not starting with '-' is a file name, kept as written:
                // a colon in it belongs to the path (C:\...).
                if (!a.StartsWith("-"))
                {
                    result[a] = null;
                    continue;
                }

                // -switch or -switch:value; only the switch is case-insensitive.
                int colon = a.IndexOf(':');
                string k = colon < 0 ? a : a.Substring(0, colon);
                string v = colon < 0 ? null : a.Substring(colon + 1);

                if (noCase)
                    k = k.ToLowerInvariant();
                if (aliases.ContainsKey(k))
                    k = aliases[k];

                result[k] = v;
            }
            
            return result;
        }

        public static IEnumerable<string> Split(this string str,
                                            Func<char, bool> controller)
        {
            int nextPiece = 0;

            for (int c = 0; c < str.Length; c++)
            {
                if (controller(str[c]))
                {
                    yield return str.Substring(nextPiece, c - nextPiece);
                    nextPiece = c + 1;
                }
            }

            yield return str.Substring(nextPiece);
        }

        public static string TrimMatchingQuotes(this string input, char quote)
        {
            if ((input.Length >= 2) &&
                (input[0] == quote) && (input[input.Length - 1] == quote))
                return input.Substring(1, input.Length - 2);

            return input;
        }
    }
}