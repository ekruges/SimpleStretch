using System.Runtime.InteropServices;
using SimpleStretch.Native;

namespace SimpleStretch.Display;

public readonly record struct DisplayKey(uint AdapterLow, int AdapterHigh, uint TargetId)
{
    public override string ToString() => $"{AdapterLow:X}:{AdapterHigh:X}:{TargetId}";
}

public sealed record DisplayInfo(
    DisplayKey Key,
    string Name,
    int NativeWidth,
    int NativeHeight,
    int CurrentWidth,
    int CurrentHeight,
    double RefreshHz,
    bool IsPrimary,
    string Gpu)
{
    public string NativeText => $"{NativeWidth}x{NativeHeight}";
    public string CurrentText => $"{CurrentWidth}x{CurrentHeight}";
    public bool IsStretchedNow => CurrentWidth != NativeWidth || CurrentHeight != NativeHeight;
}

public sealed class DisplaySnapshot
{
    internal PathInfo[] Paths = Array.Empty<PathInfo>();
    internal ModeInfo[] Modes = Array.Empty<ModeInfo>();
    public DateTime TakenAt { get; init; } = DateTime.Now;
    public bool IsEmpty => Paths.Length == 0;
}

public enum ScalingMethod
{
    Gpu,
    Display,
}

public sealed record ApplyResult(bool Ok, string Message)
{
    public static ApplyResult Success(string m = "ok") => new(true, m);
    public static ApplyResult Fail(string m) => new(false, m);
}

public static class DisplayService
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(string? deviceName, IntPtr devMode, IntPtr hwnd, uint flags, IntPtr param);

    private static (PathInfo[] paths, ModeInfo[] modes) Query()
    {
        int rc = DisplayApi.GetDisplayConfigBufferSizes(DisplayApi.QDC_ONLY_ACTIVE_PATHS, out uint numPaths, out uint numModes);
        if (rc != DisplayApi.ERROR_SUCCESS)
            throw new InvalidOperationException($"GetDisplayConfigBufferSizes failed ({rc})");

        var paths = new PathInfo[numPaths];
        var modes = new ModeInfo[numModes];
        rc = DisplayApi.QueryDisplayConfig(DisplayApi.QDC_ONLY_ACTIVE_PATHS, ref numPaths, paths, ref numModes, modes, IntPtr.Zero);
        if (rc != DisplayApi.ERROR_SUCCESS)
            throw new InvalidOperationException($"QueryDisplayConfig failed ({rc})");

        if (numPaths != paths.Length) Array.Resize(ref paths, (int)numPaths);
        if (numModes != modes.Length) Array.Resize(ref modes, (int)numModes);
        return (paths, modes);
    }

    public static DisplaySnapshot Capture()
    {
        var (paths, modes) = Query();
        return new DisplaySnapshot { Paths = paths, Modes = modes };
    }

    private static DisplayKey KeyOf(in PathInfo p) =>
        new(p.TargetInfo.AdapterId.LowPart, p.TargetInfo.AdapterId.HighPart, p.TargetInfo.Id);

    private static int IndexOf(PathInfo[] paths, DisplayKey key)
    {
        for (int i = 0; i < paths.Length; i++)
            if (KeyOf(paths[i]) == key) return i;
        return -1;
    }

    private static string GpuOf(in PathInfo p)
    {
        var req = new AdapterName();
        req.Header.Type = DisplayApi.DEVICE_INFO_GET_ADAPTER_NAME;
        req.Header.Size = (uint)Marshal.SizeOf<AdapterName>();
        req.Header.AdapterId = p.TargetInfo.AdapterId;
        req.Header.Id = p.TargetInfo.Id;
        if (DisplayApi.DisplayConfigGetDeviceInfo(ref req) != DisplayApi.ERROR_SUCCESS)
            return "unknown";

        string path = req.AdapterDevicePath ?? "";
        int i = path.IndexOf("VEN_", StringComparison.OrdinalIgnoreCase);
        string vendor = "unknown vendor";
        if (i >= 0 && path.Length >= i + 8)
        {
            vendor = path.Substring(i + 4, 4).ToUpperInvariant() switch
            {
                "10DE" => "NVIDIA",
                "1002" or "1022" => "AMD",
                "8086" => "Intel",
                "1414" => "Microsoft virtual",
                "5143" => "Qualcomm",
                _ => "vendor " + path.Substring(i + 4, 4),
            };
        }
        return vendor;
    }

    private static string FriendlyName(in PathInfo p)
    {
        var req = new TargetDeviceName();
        req.Header.Type = DisplayApi.DEVICE_INFO_GET_TARGET_NAME;
        req.Header.Size = (uint)Marshal.SizeOf<TargetDeviceName>();
        req.Header.AdapterId = p.TargetInfo.AdapterId;
        req.Header.Id = p.TargetInfo.Id;
        if (DisplayApi.DisplayConfigGetDeviceInfo(ref req) == DisplayApi.ERROR_SUCCESS
            && !string.IsNullOrWhiteSpace(req.MonitorFriendlyDeviceName))
            return req.MonitorFriendlyDeviceName.Trim();
        return $"Display {p.TargetInfo.Id}";
    }

    private static (int w, int h) PreferredMode(in PathInfo p, int fallbackW, int fallbackH)
    {
        var req = new TargetPreferredMode();
        req.Header.Type = DisplayApi.DEVICE_INFO_GET_TARGET_PREFERRED_MODE;
        req.Header.Size = (uint)Marshal.SizeOf<TargetPreferredMode>();
        req.Header.AdapterId = p.TargetInfo.AdapterId;
        req.Header.Id = p.TargetInfo.Id;
        if (DisplayApi.DisplayConfigGetDeviceInfo(ref req) == DisplayApi.ERROR_SUCCESS && req.Width > 0 && req.Height > 0)
            return ((int)req.Width, (int)req.Height);
        return (fallbackW, fallbackH);
    }

    public static List<DisplayInfo> GetDisplays()
    {
        var (paths, modes) = Query();
        var list = new List<DisplayInfo>();

        for (int i = 0; i < paths.Length; i++)
        {
            var p = paths[i];
            uint smi = p.SourceInfo.ModeInfoIdx;
            if (smi == DisplayApi.DISPLAYCONFIG_PATH_MODE_IDX_INVALID || smi >= modes.Length) continue;

            var src = modes[smi].SourceMode;
            int curW = (int)src.Width, curH = (int)src.Height;

            int sigW = curW, sigH = curH;
            uint tmi = p.TargetInfo.ModeInfoIdx;
            if (tmi != DisplayApi.DISPLAYCONFIG_PATH_MODE_IDX_INVALID && tmi < modes.Length)
            {
                sigW = (int)modes[tmi].TargetMode.ActiveSize.Cx;
                sigH = (int)modes[tmi].TargetMode.ActiveSize.Cy;
            }

            var (natW, natH) = PreferredMode(p, sigW, sigH);

            uint rotation = p.TargetInfo.Rotation;
            if (rotation == 2 || rotation == 4) (natW, natH) = (natH, natW);

            bool primary = src.Position.X == 0 && src.Position.Y == 0;

            list.Add(new DisplayInfo(KeyOf(p), FriendlyName(p), natW, natH, curW, curH,
                                     Math.Round(p.TargetInfo.RefreshRate.AsHz, 2), primary, GpuOf(p)));
        }

        return list.OrderByDescending(d => d.IsPrimary).ToList();
    }

    public static DisplayInfo? Find(DisplayKey key)
    {
        try
        {
            return GetDisplays().FirstOrDefault(d => d.Key == key);
        }
        catch
        {
            return null;
        }
    }

    private static ApplyResult Push(PathInfo[] paths, ModeInfo[] modes, bool persist)
    {
        uint flags = DisplayApi.SDC_APPLY | DisplayApi.SDC_USE_SUPPLIED_DISPLAY_CONFIG;
        if (persist) flags |= DisplayApi.SDC_SAVE_TO_DATABASE;

        int rc = DisplayApi.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, flags);
        if (rc == DisplayApi.ERROR_SUCCESS) return ApplyResult.Success("strict");

        rc = DisplayApi.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, flags | DisplayApi.SDC_ALLOW_CHANGES);
        return rc == DisplayApi.ERROR_SUCCESS
            ? ApplyResult.Success("relaxed")
            : ApplyResult.Fail($"SetDisplayConfig failed ({rc})");
    }

    public static ApplyResult ApplyStretch(DisplayKey key, int width, int height, Scaling scaling = Scaling.Stretched)
        => ApplyStretch(key, width, height, ScalingMethod.Gpu, scaling);

    public static ApplyResult ApplyStretch(DisplayKey key, int width, int height, ScalingMethod method, Scaling scaling = Scaling.Stretched)
    {
        if (width < 320 || height < 240) return ApplyResult.Fail("Resolution is too small.");
        if (width > 16384 || height > 16384) return ApplyResult.Fail("Resolution is too large.");

        var (paths, modes) = Query();
        int idx = IndexOf(paths, key);
        if (idx < 0) return ApplyResult.Fail("That monitor is no longer connected.");

        uint smi = paths[idx].SourceInfo.ModeInfoIdx;
        if (smi == DisplayApi.DISPLAYCONFIG_PATH_MODE_IDX_INVALID || smi >= modes.Length)
            return ApplyResult.Fail("Monitor has no source mode to modify.");

        modes[smi].SourceMode.Width = (uint)width;
        modes[smi].SourceMode.Height = (uint)height;
        paths[idx].TargetInfo.Scaling = (uint)scaling;

        if (method == ScalingMethod.Display)
        {
            paths[idx].TargetInfo.ModeInfoIdx = DisplayApi.DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
            paths[idx].TargetInfo.Scaling = (uint)Scaling.Preferred;
        }

        var pushed = Push(paths, modes, persist: false);
        if (!pushed.Ok) return pushed;

        var after = GetDisplays().FirstOrDefault(d => d.Key == key);
        if (after is null) return ApplyResult.Fail("Monitor vanished after applying.");
        if (after.CurrentWidth != width || after.CurrentHeight != height)
            return ApplyResult.Fail($"Driver refused it - asked for {width}x{height}, got {after.CurrentText}.");

        return ApplyResult.Success($"{width}x{height} stretched to fill {after.NativeText}");
    }

    public static ApplyResult ApplyScalingOnly(DisplayKey key, Scaling scaling = Scaling.Stretched)
    {
        var (paths, modes) = Query();
        int idx = IndexOf(paths, key);
        if (idx < 0) return ApplyResult.Fail("That monitor is no longer connected.");

        paths[idx].TargetInfo.Scaling = (uint)scaling;
        var pushed = Push(paths, modes, persist: false);
        return pushed.Ok ? ApplyResult.Success($"Scaling forced to {scaling}") : pushed;
    }

    public static ApplyResult ResetToNative()
    {
        var displays = GetDisplays();
        if (displays.Count == 0) return ApplyResult.Fail("No displays found.");

        var problems = new List<string>();
        foreach (var d in displays)
        {
            var r = ApplyStretch(d.Key, d.NativeWidth, d.NativeHeight, Scaling.Preferred);
            if (!r.Ok) problems.Add($"{d.Name}: {r.Message}");
        }

        return problems.Count == 0
            ? ApplyResult.Success($"Reset {displays.Count} display(s) to native.")
            : ApplyResult.Fail(string.Join("; ", problems));
    }

    public static ApplyResult Restore(DisplaySnapshot snapshot)
    {
        if (snapshot.IsEmpty) return ApplyResult.Fail("Empty snapshot.");

        var result = Push(snapshot.Paths, snapshot.Modes, persist: false);
        if (result.Ok) return result;

        ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        return ApplyResult.Fail(result.Message + " (fell back to a Windows display reset)");
    }
}
