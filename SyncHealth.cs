namespace SubmarineTrackerSync;

internal enum SyncState { Waiting, Connected, Delayed, Failed }

// Monotonic milliseconds. UTC clock changes must not affect polling.
internal sealed class SyncHealth
{
    private long? completed;
    private long? succeeded;
    public int Failures { get; private set; }

    public void Reset()
    {
        completed = succeeded = null;
        Failures = 0;
    }

    public void Complete(long now, bool success)
    {
        completed = now;
        if (success)
        {
            succeeded = now;
            Failures = 0;
        }
        else Failures++;
    }

    public long? Age(long now) => succeeded.HasValue ? Math.Max(0, now - succeeded.Value) : null;

    public bool Due(long now, int poll, int retry) =>
        !completed.HasValue || now - completed.Value >= 1000L * (Failures == 0 ? poll : retry);

    public SyncState State(long now, int poll)
    {
        if (Failures >= 3) return SyncState.Failed;
        if (Failures > 0) return SyncState.Delayed;
        if (!succeeded.HasValue) return SyncState.Waiting;
        return now - succeeded.Value > 1000L * poll ? SyncState.Delayed : SyncState.Connected;
    }
}
