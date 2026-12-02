namespace ObsidianMM.Deployment;

/// <summary>Points in a deployment where tests can simulate the process dying.</summary>
public enum FaultPoint
{
    AfterBegin,
    AfterBackup,
    AfterIntent,

    /// <summary>The target's folder exists; the temporary file is about to be written into it.</summary>
    BeforeWrite,

    /// <summary>The temporary file's name is journaled; nothing has been copied yet (CQA-03, not hit yet: tests first).</summary>
    AfterTempPlanned,

    /// <summary>The temporary file is copied and verified; its "written" record is not journaled yet (CQA-03, not hit yet).</summary>
    AfterTempCopy,
    AfterTempWrite,
    AfterMove,
    AfterDone,
    BeforeDatabaseCommit,
    AfterDatabaseCommit,
    DuringRecovery,
}

/// <summary>Thrown by a fault injector to model a crash. Deployment does not catch it, exactly like a real crash.</summary>
public sealed class SimulatedCrashException(FaultPoint point, int seq) : Exception($"Simulated crash at {point} (step {seq}).")
{
    public FaultPoint Point { get; } = point;

    public int Seq { get; } = seq;
}

public interface IFaultInjector
{
    void Hit(FaultPoint point, int seq);
}

/// <summary>Production: never injects.</summary>
public sealed class NoFaults : IFaultInjector
{
    public static NoFaults Instance { get; } = new();

    public void Hit(FaultPoint point, int seq)
    {
    }
}

/// <summary>Test helper: crashes once at the given point and step (-1 = any step).</summary>
public sealed class CrashAt(FaultPoint point, int seq = -1) : IFaultInjector
{
    private bool _fired;

    public void Hit(FaultPoint p, int s)
    {
        if (!_fired && p == point && (seq < 0 || s == seq))
        {
            _fired = true;
            throw new SimulatedCrashException(p, s);
        }
    }
}
