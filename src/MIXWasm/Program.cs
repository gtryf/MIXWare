using System.Runtime.InteropServices.JavaScript;
using MIXSession;

return;

public static partial class Engine
{
    private static readonly Session session = new Session();

    [JSExport]
    public static string Handle(string requestJson) => session.Handle(requestJson);
}
