using System.Diagnostics;
using System.Runtime.InteropServices;
using SimpleStretch.Display;
using SimpleStretch.Native;

namespace SimpleStretch;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
    private const int ATTACH_PARENT_PROCESS = -1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);

    public const string InstanceMutexName = "SimpleStretch.SingleInstance";

    public static readonly uint WM_SHOW_EXISTING = RegisterWindowMessage("SimpleStretch.ShowWindow");

    private static Mutex? _instanceMutex;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0].Equals("--selftest", StringComparison.OrdinalIgnoreCase))
        {
            AttachConsole(ATTACH_PARENT_PROCESS);
            return SelfTest(args);
        }

        if (args.Length > 0 && args[0].Equals("--reset", StringComparison.OrdinalIgnoreCase))
        {
            AttachConsole(ATTACH_PARENT_PROCESS);
            var reset = DisplayService.ResetToNative();
            Console.WriteLine();
            Console.WriteLine(reset.Ok ? $"OK: {reset.Message}" : $"Failed: {reset.Message}");
            Console.WriteLine();
            return reset.Ok ? 0 : 1;
        }

        _instanceMutex = new Mutex(true, InstanceMutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            PostMessage(HWND_BROADCAST, WM_SHOW_EXISTING, IntPtr.Zero, IntPtr.Zero);
            return 0;
        }

        try
        {
            using (var self = Process.GetCurrentProcess())
                self.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch
        {
        }

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new UI.MainForm());
        }
        finally
        {
            _instanceMutex.ReleaseMutex();
            _instanceMutex.Dispose();
        }
        return 0;
    }

    private static int SelfTest(string[] args)
    {
        Console.WriteLine();
        const string banner = "SimpleStretch self-test";
        Console.WriteLine(banner);
        Console.WriteLine(new string('=', banner.Length));

        List<DisplayInfo> displays;
        try
        {
            displays = DisplayService.GetDisplays();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAILED to read display config: {ex.Message}");
            return 1;
        }

        foreach (var d in displays)
        {
            Console.WriteLine();
            Console.WriteLine($"  {d.Name}{(d.IsPrimary ? "  (primary)" : "")}");
            Console.WriteLine($"    key       : {d.Key}");
            Console.WriteLine($"    native    : {d.NativeText}");
            Console.WriteLine($"    current   : {d.CurrentText} @ {d.RefreshHz} Hz");
            Console.WriteLine($"    stretched : {d.IsStretchedNow}");
            Console.WriteLine($"    driven by : {d.Gpu}");
        }

        if (args.Length >= 4 && args[1].Equals("apply", StringComparison.OrdinalIgnoreCase))
        {
            int w = int.Parse(args[2]);
            int h = int.Parse(args[3]);
            int seconds = args.Length >= 5 ? int.Parse(args[4]) : 6;
            var target = displays.First(d => d.IsPrimary);

            Console.WriteLine();
            Console.WriteLine($"Applying {w}x{h} stretched on '{target.Name}' for {seconds}s...");

            var snapshot = DisplayService.Capture();
            try
            {
                var before = DisplayService.GetDisplays().First(d => d.Key == target.Key);
                var r = DisplayService.ApplyStretch(target.Key, w, h);
                Console.WriteLine($"  apply  -> ok={r.Ok}  {r.Message}");
                if (r.Ok)
                {
                    var live = DisplayService.GetDisplays().First(d => d.Key == target.Key);
                    long livePx = (long)live.CurrentWidth * live.CurrentHeight;
                    long nativePx = (long)live.NativeWidth * live.NativeHeight;
                    Console.WriteLine($"  live   -> {live.CurrentText} @ {live.RefreshHz} Hz  (was {before.CurrentText} @ {before.RefreshHz} Hz)");
                    Console.WriteLine($"  hz     -> {(Math.Abs(live.RefreshHz - before.RefreshHz) < 0.5 ? "PRESERVED" : "CHANGED - this alone would cost frames")}");
                    Console.WriteLine($"  pixels -> {livePx:N0} vs {nativePx:N0} native  ({100.0 - livePx * 100.0 / nativePx:F1}% fewer)");
                    Thread.Sleep(seconds * 1000);
                }
            }
            finally
            {
                var rr = DisplayService.Restore(snapshot);
                Console.WriteLine($"  restore-> ok={rr.Ok}  {rr.Message}");
                Thread.Sleep(600);
                var now = DisplayService.GetDisplays().First(d => d.IsPrimary);
                Console.WriteLine($"  now    -> {now.CurrentText}");
            }
        }

        Console.WriteLine();
        return 0;
    }
}
