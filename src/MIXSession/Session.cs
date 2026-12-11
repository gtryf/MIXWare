using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MIXLib;
using MIXLib.Parser;

namespace MIXSession
{
    // One machine and the program assembled for it. Requests and responses are JSON,
    // so that any host (a browser worker, a server) can drive it the same way.
    public class Session
    {
        private List<MemoryCell> image;
        private int start;
        private LineInfo[] lines;
        private Dictionary<int, string> inputs = new Dictionary<int, string>();

        public string Handle(string requestJson)
        {
            int id = 0;
            try
            {
                var request = JsonSerializer.Deserialize(requestJson, MessageContext.Default.Request)
                    ?? throw new ArgumentException("The request is empty.");
                id = request.Id;
                return Write(Dispatch(request));
            }
            catch (Exception e)
            {
                return Write(new Response(id, false, Error: e.Message));
            }
        }

        private static string Write(Response response) =>
            JsonSerializer.Serialize(response, MessageContext.Default.Response);

        private Response Dispatch(Request request) => request.Op switch
        {
            "assemble" => new Response(request.Id, true, Assembly: Assemble(request.Source ?? "", request.Inputs)),
            _ => throw new ArgumentException("Unknown op: " + request.Op)
        };

        private AssembleResult Assemble(string source, Dictionary<int, string> newInputs)
        {
            inputs = newInputs ?? new Dictionary<int, string>();

            var parser = new Parser(new StringReader(source));
            parser.ParseProgram();

            var errors = parser.Errors.Select(Convert).ToArray();
            var warnings = parser.Warnings.Select(Convert).ToArray();
            var cells = parser.Assembly.ToList();

            lines = MapLines(source, cells);
            if (errors.Length > 0)
            {
                image = null;
                return new AssembleResult(false, errors, warnings, lines, null);
            }

            image = cells;
            start = parser.StartLoc.Value;
            return new AssembleResult(true, errors, warnings, lines, start);
        }

        // The parser counts columns from 0 and uses 0 for a message about the whole line.
        private static Diagnostic Convert(ErrorInfo e) =>
            new Diagnostic(e.Line, e.Column == 0 ? 0 : e.Column + 1, e.Text);

        // Words the parser inserts at END (literals, undefined symbols) have no source line
        // of their own: they belong to the END line. A line is executable when its operation
        // is an instruction, not a pseudo-operation.
        private static LineInfo[] MapLines(string source, List<MemoryCell> cells)
        {
            var kinds = LineKinds(source);
            int endLine = kinds.FirstOrDefault(k => k.Value == TokenType.END).Key;

            return cells
                .GroupBy(c => c.SourceLocation == 0 ? endLine : c.SourceLocation)
                .Where(g => g.Key > 0)
                .OrderBy(g => g.Key)
                .Select(g => new LineInfo(
                    g.Key,
                    g.Select(c => c.Location).OrderBy(a => a).ToArray(),
                    kinds.TryGetValue(g.Key, out var kind) && kind == TokenType.KEYWORD && g.Key != endLine))
                .ToArray();
        }

        // The kind of operation on each line, as the scanner reads it.
        private static Dictionary<int, TokenType> LineKinds(string source)
        {
            var kinds = new Dictionary<int, TokenType>();
            var reader = new StringReader(source);
            string text;
            for (int line = 1; (text = reader.ReadLine()) != null; line++)
            {
                if (string.IsNullOrEmpty(text.Trim()) || text[0] == '*')
                    continue;
                try
                {
                    var op = new Scanner(line, text).Tokens.SkipWhile(t => t.Type == TokenType.LABEL).FirstOrDefault();
                    kinds[line] = op.Type;
                }
                catch (ScannerException)
                {
                }
            }
            return kinds;
        }
    }
}
