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
                var r = DisplayService.ApplyStretch(target.Key, w, h);
                Console.WriteLine($"  apply  -> ok={r.Ok}  {r.Message}");
                if (r.Ok)
                {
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
