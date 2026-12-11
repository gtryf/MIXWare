using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MIXSession
{
    // Text: a terminal input line.
    public record Request(int Id, string Op, string Source = null, Dictionary<int, string> Inputs = null,
                          int? MaxSteps = null, bool StopAtBreakpoints = true, int[] Lines = null,
                          int From = 0, int Count = 0, string Text = null, int Unit = 0);

    // Every response carries the request's id, whether it succeeded and either its payload or the error.
    public record Response(int Id, bool Ok, string Error = null, AssembleResult Assembly = null,
                           MachineState State = null, int[] Breakpoints = null, MemoryRow[] Memory = null);

    public record AssembleResult(bool Ok, Diagnostic[] Errors, Diagnostic[] Warnings,
                                 LineInfo[] Lines, int? Start);

    // Line and Column are 1-based; Column 0 means the whole line.
    public record Diagnostic(int Line, int Column, string Text);

    // Executable: the line holds an instruction word.
    public record LineInfo(int Line, int[] Addresses, bool Executable);

    // Stop: none, halted, breakpoint, budget, fault, waitingForInput or stopped.
    // Line: the source line of PC, or null when it has none.
    // Output: the text each unit wrote since the last response.
    // Messages: the lines the engine wrote since the last response.
    public record MachineState(string Stop, string StopMessage, int PC, int? Line,
                               Reg A, Reg X, Reg J, Reg[] I, bool Overflow, string Comparison,
                               long Time, long Steps, LineCount[] Counts,
                               Dictionary<int, string> Output, string[] Messages);

    public record Reg(string Sign, int[] Bytes, long Value);

    public record LineCount(int Line, long Count, long Units);

    // For a tape or disk, Location is the word's place on the unit.
    public record MemoryRow(int Location, string Sign, int[] Bytes, long Value, string Disassembly);

    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                                 DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonSerializable(typeof(Request))]
    [JsonSerializable(typeof(Response))]
    public partial class MessageContext : JsonSerializerContext
    {
    }
}
