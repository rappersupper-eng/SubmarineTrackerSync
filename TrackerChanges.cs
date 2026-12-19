namespace SubmarineTrackerSync;

// File notifications arrive on worker threads. Only Tick consumes them.
internal sealed class TrackerChanges
{
    private long due = long.MaxValue;

    internal void Signal(long now) =>
        Interlocked.CompareExchange(ref due, now + 200, long.MaxValue);

    internal bool Take(long now)
    {
        var target = Volatile.Read(ref due);
        return now >= target && Interlocked.CompareExchange(ref due, long.MaxValue, target) == target;
    }

    internal FileSystemWatcher Watch(string path)
    {
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
        };
        watcher.Filters.Add(Path.GetFileName(path));
        watcher.Filters.Add(Path.GetFileName(path) + "-wal");
        watcher.Changed += Changed;
        watcher.Created += Changed;
        watcher.Renamed += Changed;
        watcher.Error += (_, _) => Signal(Environment.TickCount64);
        try { watcher.EnableRaisingEvents = true; }
        catch { watcher.Dispose(); throw; }
        return watcher;
    }

    private void Changed(object sender, FileSystemEventArgs args) => Signal(Environment.TickCount64);
}
