using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MIXSession;
using Xunit;

namespace MIXSession.Tests
{
    // Drives a session through its JSON interface, as a host does.
    public class TestSession
    {
        private readonly Session session = new Session();
        private int id;

        public Response Send(Request request)
        {
            var json = session.Handle(JsonSerializer.Serialize(request with { Id = ++id }, MessageContext.Default.Request));
            var response = JsonSerializer.Deserialize(json, MessageContext.Default.Response);
            Assert.Equal(id, response.Id);
            return response;
        }

        Response Ok(Request request)
        {
            var response = Send(request);
            Assert.True(response.Ok, response.Error);
            return response;
        }

        public AssembleResult Assemble(string source, Dictionary<int, string> inputs = null) =>
            Ok(new Request(0, "assemble", Source: source, Inputs: inputs)).Assembly;

        public MachineState Reset() => Ok(new Request(0, "reset")).State;

        public MachineState Run(int maxSteps = int.MaxValue, bool stopAtBreakpoints = true) =>
            Ok(new Request(0, "run", MaxSteps: maxSteps, StopAtBreakpoints: stopAtBreakpoints)).State;

        public MachineState Step() => Ok(new Request(0, "step")).State;

        public MachineState Stop() => Ok(new Request(0, "stop")).State;

        public MachineState State() => Ok(new Request(0, "state")).State;

        public int[] Breakpoints(params int[] lines) => Ok(new Request(0, "breakpoints", Lines: lines)).Breakpoints;

        public void Input(string line) => Ok(new Request(0, "input", Text: line));

        public MemoryRow[] Memory(int from, int count) => Ok(new Request(0, "memory", From: from, Count: count)).Memory;

        public MemoryRow[] Dump(int unit) => Ok(new Request(0, "deviceDump", Unit: unit)).Memory;

        // Assembles and resets; the program must assemble.
        public static TestSession Load(string source, Dictionary<int, string> inputs = null)
        {
            var s = new TestSession();
            var r = s.Assemble(source, inputs);
            Assert.True(r.Ok, r.Errors.Length > 0 ? r.Errors[0].Text : null);
            s.Reset();
            return s;
        }

        public static string Example(string name)
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string path = Path.Combine(dir.FullName, "Examples", name);
                if (File.Exists(path))
                    return path;
            }
            throw new FileNotFoundException(name);
        }
    }
}
