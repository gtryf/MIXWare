using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MIXLib;
using MIXLib.Parser;

namespace MIXSession
{
    // One machine and the program assembled for it. Requests and responses are JSON,
    // so that any host (a browser worker, a server) can drive it the same way.
    public class Session
    {
        // The units whose output the session reports: card punch, line printer, terminal, paper tape.
        private static readonly int[] OutputUnits =
            { MIXMachine.CARD_PUNCH, MIXMachine.LINE_PRINTER, MIXMachine.TERMINAL, MIXMachine.PAPER_TAPE };

        private List<MemoryCell> image;
        private int start;
        private LineInfo[] lines = Array.Empty<LineInfo>();
        private Dictionary<int, int> lineAt = new Dictionary<int, int>();
        private Dictionary<int, string> inputs = new Dictionary<int, string>();
        private int[] breakpointLines = Array.Empty<int>();

        private MIXMachine machine;
        private readonly StringWriter messages = new StringWriter();
        private readonly Dictionary<int, MemoryStream> stores = new Dictionary<int, MemoryStream>();
        private readonly Dictionary<int, long> reported = new Dictionary<int, long>();
        private string stop = "none";
        private string stopMessage;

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

        private Response Dispatch(Request request)
        {
            var ok = new Response(request.Id, true);
            switch (request.Op)
            {
                case "assemble":
                    return ok with { Assembly = Assemble(request.Source ?? "", request.Inputs) };
                case "reset":
                    Reset();
                    return ok with { State = State() };
                case "run":
                    Run(request.MaxSteps ?? int.MaxValue, request.StopAtBreakpoints);
                    return ok with { State = State() };
                case "step":
                    Run(1, false);
                    return ok with { State = State() };
                case "stop":
                    Loaded().Running = false;
                    stop = "stopped";
                    stopMessage = null;
                    return ok with { State = State() };
                case "state":
                    return ok with { State = State() };
                case "breakpoints":
                    return ok with { Breakpoints = SetBreakpoints(request.Lines ?? Array.Empty<int>()) };
                case "input":
                    Loaded().SupplyTerminalLine(request.Text ?? "");
                    return ok;
                case "memory":
                    return ok with { Memory = Memory(request.From, request.Count) };
                case "deviceDump":
                    return ok with { Memory = Dump(request.Unit) };
                default:
                    throw new ArgumentException("Unknown op: " + request.Op);
            }
        }

        #region Assembly

        private AssembleResult Assemble(string source, Dictionary<int, string> newInputs)
        {
            inputs = newInputs ?? new Dictionary<int, string>();
            machine = null;

            var parser = new Parser(new StringReader(source));
            parser.ParseProgram();

            var errors = parser.Errors.Select(Convert).ToArray();
            var warnings = parser.Warnings.Select(Convert).ToArray();
            var cells = parser.Assembly.ToList();

            lines = MapLines(source, cells);
            lineAt = lines.SelectMany(l => l.Addresses.Select(a => (a, l.Line)))
                          .GroupBy(p => p.a).ToDictionary(g => g.Key, g => g.First().Line);
            breakpointLines = breakpointLines.Where(IsExecutable).ToArray();

            if (errors.Length > 0)
            {
                image = null;
                return new AssembleResult(false, errors, warnings, lines, null);
            }

            image = cells;
            start = parser.StartLoc.Value;
            Reset();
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

        private bool IsExecutable(int line) => lines.Any(l => l.Line == line && l.Executable);

        #endregion

        #region Machine

        private MIXMachine Loaded() =>
            machine ?? throw new InvalidOperationException("No program is loaded: assemble it first.");

        // A new machine with the program loaded and every device fresh: the same starting point every time.
        private void Reset()
        {
            if (image == null)
                throw new InvalidOperationException("No program is loaded: assemble it first.");

            messages.GetStringBuilder().Clear();
            machine = new MIXMachine { Messages = messages };
            machine.LoadImage(image);
            machine.PC = start;

            stores.Clear();
            reported.Clear();
            for (int unit = MIXMachine.TAPE1; unit <= MIXMachine.DISK8; unit++)
                Attach(unit, new MemoryStream());

            var deck = Input(MIXMachine.CARD_READER);
            machine.RedirectDevice(MIXMachine.CARD_READER, deck.Length > 0 ? new MemoryStream(deck) : null);

            Attach(MIXMachine.CARD_PUNCH, new MemoryStream());
            Attach(MIXMachine.LINE_PRINTER, new MemoryStream());
            Attach(MIXMachine.TERMINAL, new MemoryStream());

            // The paper tape holds its input first; what the program punches goes after it.
            var tape = new MemoryStream();
            var paper = Input(MIXMachine.PAPER_TAPE);
            tape.Write(paper, 0, paper.Length);
            tape.Position = 0;
            Attach(MIXMachine.PAPER_TAPE, tape);
            reported[MIXMachine.PAPER_TAPE] = paper.Length;

            AddBreakpoints();
            stop = "none";
            stopMessage = null;
        }

        private byte[] Input(int unit) =>
            inputs.TryGetValue(unit, out var text) && !string.IsNullOrEmpty(text) ? Encoding.UTF8.GetBytes(text) : Array.Empty<byte>();

        private void Attach(int unit, MemoryStream store)
        {
            machine.RedirectDevice(unit, store);
            stores[unit] = store;
            reported[unit] = 0;
        }

        private void Run(int maxSteps, bool stopAtBreakpoints)
        {
            var m = Loaded();
            if (!stopAtBreakpoints)
                m.ClearAllBreakpoints();
            StopReason reason;
            try
            {
                reason = m.Run(maxSteps);
            }
            finally
            {
                if (!stopAtBreakpoints)
                    AddBreakpoints();
            }
            stop = char.ToLowerInvariant(reason.ToString()[0]) + reason.ToString().Substring(1);
            stopMessage = reason == StopReason.Budget ? null : m.LastStopMessage;
        }

        #endregion

        #region Breakpoints

        // Breakpoints are kept by line; the engine gets the first address of each line.
        private int[] SetBreakpoints(int[] requested)
        {
            breakpointLines = requested.Where(IsExecutable).Distinct().OrderBy(l => l).ToArray();
            AddBreakpoints();
            return breakpointLines;
        }

        private void AddBreakpoints()
        {
            if (machine == null)
                return;
            machine.ClearAllBreakpoints();
            foreach (var line in breakpointLines)
                machine.AddBreakpoint(lines.First(l => l.Line == line).Addresses[0]);
        }

        #endregion

        #region State

        private MachineState State()
        {
            var m = Loaded();

            var output = new Dictionary<int, string>();
            foreach (var unit in OutputUnits)
            {
                var bytes = stores[unit].ToArray();
                long from = reported[unit];
                if (bytes.Length > from)
                {
                    output[unit] = Encoding.UTF8.GetString(bytes, (int)from, bytes.Length - (int)from);
                    reported[unit] = bytes.Length;
                }
            }

            var written = messages.ToString();
            messages.GetStringBuilder().Clear();
            var messageLines = written.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();

            var counts = lines.Where(l => l.Executable)
                .Select(l => new LineCount(l.Line,
                    l.Addresses.Sum(a => m.ExecutionCounts[a]),
                    l.Addresses.Sum(a => m.ExecutionUnits[a])))
                .ToArray();

            return new MachineState(
                stop, stopMessage, m.PC, lineAt.TryGetValue(m.PC, out var line) ? line : null,
                Register(m.A, 1), Register(m.X, 1), Register(m.J, 4),
                m.I.Select(r => Register(r, 4)).ToArray(),
                m.Overflow, m.CI.ToString().ToLowerInvariant(),
                m.ExecutionTime, m.ExecutionCounts.Sum(), counts,
                output, messageLines);
        }

        // An index register and rJ have two bytes; rA and rX have five.
        private static Reg Register(MIXWord w, byte firstByte) =>
            new Reg(SignOf(w), Enumerable.Range(firstByte, 6 - firstByte).Select(b => w[(byte)b]).ToArray(), w.Value);

        private static string SignOf(MIXWord w) => w.Sign == Sign.Negative ? "-" : "+";

        private static MemoryRow Row(int location, MIXWord w, string disassembly) =>
            new MemoryRow(location, SignOf(w), Enumerable.Range(1, 5).Select(b => w[(byte)b]).ToArray(), w.Value, disassembly);

        private MemoryRow[] Memory(int from, int count)
        {
            var m = Loaded();
            from = Math.Clamp(from, 0, m.Memory.Length);
            count = Math.Clamp(count, 0, m.Memory.Length - from);
            return Enumerable.Range(from, count).Select(a => Row(a, m.Memory[a], Disassemble(m, m.Memory[a]))).ToArray();
        }

        // As the book writes an instruction: OP ADDRESS,I(F), with F only when it is not the default.
        private static string Disassemble(MIXMachine m, MIXWord w)
        {
            var info = m.Disassemble(w);
            if (info == null)
                return "";
            var text = info.Name + " " + w[0, 2];
            if (w[3] != 0)
                text += "," + w[3];
            if (w[4] != info.DefaultField)
                text += "(" + w[4] / 8 + ":" + w[4] % 8 + ")";
            return text;
        }

        // The words a tape or disk holds, in the order they are stored.
        private MemoryRow[] Dump(int unit)
        {
            Loaded();
            if (unit < MIXMachine.TAPE1 || unit > MIXMachine.DISK8)
                throw new ArgumentException("Unit " + unit + " is not a tape or a disk.");

            var bytes = stores[unit].ToArray();
            int size = new MIXWord().ToByteArray().Length;
            return Enumerable.Range(0, bytes.Length / size)
                .Select(i => Row(i, MIXWord.FromByteArray(bytes.Skip(i * size).Take(size).ToArray()), ""))
                .ToArray();
        }

        #endregion
    }
}
