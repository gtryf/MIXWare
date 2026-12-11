using System.Linq;
using System.Text.Json;
using MIXSession;
using Xunit;

namespace MIXSession.Tests
{
    public class AssembleTests
    {
        static AssembleResult Assemble(string source)
        {
            var request = new Request(1, "assemble", Source: source);
            var json = new Session().Handle(JsonSerializer.Serialize(request, MessageContext.Default.Request));
            var response = JsonSerializer.Deserialize(json, MessageContext.Default.Response);
            Assert.True(response.Ok, response.Error);
            return response.Assembly;
        }

        [Fact]
        public void AnErrorComesBackAtItsLineAndColumn()
        {
            // A symbol not yet defined is a future reference only when it is the whole address
            // (1.3.2, rule 11); inside an expression it has no value.
            var r = Assemble(" LDA 1+FOO\n HLT\n END 0\n");
            Assert.False(r.Ok);
            var e = Assert.Single(r.Errors);
            Assert.Equal(1, e.Line);
            Assert.Equal(8, e.Column);           // F of FOO, 1-based
            Assert.Contains("Undefined symbol", e.Text);
        }

        [Fact]
        public void AFutureReferenceIsNotAnError()
        {
            var r = Assemble(" LDA FOO\n HLT\n END 0\n");
            Assert.True(r.Ok);
            Assert.Empty(r.Errors);
        }

        [Fact]
        public void AWholeLineErrorHasColumnZero()
        {
            var r = Assemble("ABCDEFGHIJK NOP\n END 0\n");
            Assert.False(r.Ok);
            Assert.Equal(1, r.Errors[0].Line);
            Assert.Equal(0, r.Errors[0].Column);
        }

        [Fact]
        public void EachInstructionLineMapsToItsAddress()
        {
            var r = Assemble("* c\nX EQU 5\n ORIG 100\nS NOP\n HLT\n END S\n");
            Assert.Equal(new[] { 100 }, r.Lines.Single(l => l.Line == 4).Addresses);
            Assert.True(r.Lines.Single(l => l.Line == 4).Executable);
            Assert.DoesNotContain(r.Lines, l => l.Line == 2);    // EQU has no word
            Assert.Equal(100, r.Start);
        }

        [Fact]
        public void AConstantIsNotExecutable()
        {
            var r = Assemble(" HLT\nC CON 5\n END 0\n");
            Assert.False(r.Lines.Single(l => l.Line == 2).Executable);
        }

        [Fact]
        public void AnInstructionWithAFutureReferenceKeepsItsLine()
        {
            var r = Assemble(" JMP L\nL HLT\n END 0\n");
            Assert.Equal(new[] { 0 }, r.Lines.Single(l => l.Line == 1).Addresses);
            Assert.True(r.Lines.Single(l => l.Line == 1).Executable);
        }

        [Fact]
        public void LiteralsBelongToTheEndLineAndAreNotExecutable()
        {
            var r = Assemble(" LDA =5=\n HLT\n END 0\n");
            var end = r.Lines.Single(l => l.Line == 3);
            Assert.Equal(new[] { 2 }, end.Addresses);
            Assert.False(end.Executable);
        }

        [Fact]
        public void AnUnknownOpIsAnErrorAndTheSessionGoesOn()
        {
            var s = new Session();
            Assert.Contains("\"ok\":false", s.Handle("{\"id\":1,\"op\":\"nope\"}"));
            Assert.Contains("\"ok\":true", s.Handle("{\"id\":2,\"op\":\"assemble\",\"source\":\" HLT\\n END 0\\n\"}"));
        }

        [Fact]
        public void TheResponseEchoesTheId()
        {
            var json = new Session().Handle("{\"id\":42,\"op\":\"nope\"}");
            Assert.Contains("\"id\":42", json);
            Assert.Contains("\"error\":", json);
        }

        [Fact]
        public void MalformedJsonIsAnError() =>
            Assert.Contains("\"ok\":false", new Session().Handle("{not json"));
    }
}
