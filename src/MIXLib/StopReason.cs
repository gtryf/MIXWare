namespace MIXLib
{
    /// <summary>Why the machine stopped running.</summary>
    public enum StopReason
    {
        None,
        Halted,
        Breakpoint,
        Budget,
        Fault,
        WaitingForInput
    }
}
