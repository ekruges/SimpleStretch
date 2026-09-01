using System.Diagnostics;

namespace SimpleStretch.Core;

public sealed class GameWatcher : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly HashSet<string> _running = new(StringComparer.OrdinalIgnoreCase);

    private Func<IEnumerable<GameProfile>> _source = Array.Empty<GameProfile>;

    public event Action<GameProfile>? GameStarted;

    public event Action<GameProfile>? GameStopped;

    public GameWatcher()
    {
        _timer.Interval = 2000;
        _timer.Tick += (_, _) => Poll();
    }

    public void Start(Func<IEnumerable<GameProfile>> source)
    {
        _source = source;

        foreach (var p in _source().Where(p => p.Enabled))
            if (IsRunning(p)) _running.Add(p.Exe);

        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void ResetBaseline() => _running.Clear();

    private static bool IsRunning(GameProfile p)
    {
        try
        {
            return Process.GetProcessesByName(p.ProcessName).Length > 0;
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

        foreach (var p in profiles)
        {
            bool now = IsRunning(p);
            bool was = _running.Contains(p.Exe);

            if (now && !was)
            {
                _running.Add(p.Exe);
                GameStarted?.Invoke(p);
            }
            else if (!now && was)
            {
                _running.Remove(p.Exe);
                GameStopped?.Invoke(p);
            }
        }

        _running.RemoveWhere(exe => !profiles.Any(p => p.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase)));
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
    }
}
