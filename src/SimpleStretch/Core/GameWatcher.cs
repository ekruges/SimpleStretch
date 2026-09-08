using System.Diagnostics;

namespace SimpleStretch.Core;

public sealed class GameWatcher : IDisposable
{
    private const int TickMs = 2000;
    private const int ScanIntervalIdleMs = 2000;
    private const int ScanIntervalBusyMs = 6000;

    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly Dictionary<string, Process> _running = new(StringComparer.OrdinalIgnoreCase);

    private Func<IEnumerable<GameProfile>> _source = Array.Empty<GameProfile>;
    private DateTime _nextScan = DateTime.MinValue;

    public event Action<GameProfile>? GameStarted;
    public event Action<GameProfile>? GameStopped;

    public GameWatcher()
    {
        _timer.Interval = TickMs;
        _timer.Tick += (_, _) => Poll();
    }

    public void Start(Func<IEnumerable<GameProfile>> source)
    {
        _source = source;
        foreach (var p in _source().Where(p => p.Enabled))
        {
            var handle = FindProcess(p);
            if (handle is not null) _running[p.Exe] = handle;
        }
        _nextScan = DateTime.UtcNow.AddMilliseconds(ScanIntervalIdleMs);
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void ResetBaseline()
    {
        foreach (var h in _running.Values) h.Dispose();
        _running.Clear();
        _nextScan = DateTime.MinValue;
    }

    private static Process? FindProcess(GameProfile p)
    {
        try
        {
            var found = Process.GetProcessesByName(p.ProcessName);
            if (found.Length == 0) return null;
            for (int i = 1; i < found.Length; i++) found[i].Dispose();
            return found[0];
        }
        catch
        {
            return null;
        }
    }

    private static bool StillAlive(Process handle)
    {
        try
        {
            return !handle.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private void Poll()
    {
        List<GameProfile> profiles;
        try
        {
            profiles = _source().Where(p => p.Enabled && !string.IsNullOrWhiteSpace(p.Exe)).ToList();
        }
        catch
        {
            return;
        }

        foreach (var exe in _running.Keys.ToList())
        {
            if (profiles.Any(p => p.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;
            _running[exe].Dispose();
            _running.Remove(exe);
        }

        foreach (var p in profiles.Where(p => _running.ContainsKey(p.Exe)).ToList())
        {
            var handle = _running[p.Exe];
            if (StillAlive(handle)) continue;

            handle.Dispose();
            _running.Remove(p.Exe);
            GameStopped?.Invoke(p);
        }

        bool busy = _running.Count > 0;
        if (DateTime.UtcNow < _nextScan) return;
        _nextScan = DateTime.UtcNow.AddMilliseconds(busy ? ScanIntervalBusyMs : ScanIntervalIdleMs);

        foreach (var p in profiles)
        {
            if (_running.ContainsKey(p.Exe)) continue;

            var handle = FindProcess(p);
            if (handle is null) continue;

            _running[p.Exe] = handle;
            GameStarted?.Invoke(p);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
        foreach (var h in _running.Values) h.Dispose();
        _running.Clear();
    }
}
