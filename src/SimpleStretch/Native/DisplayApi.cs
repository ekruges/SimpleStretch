using System.Runtime.InteropServices;

namespace SimpleStretch.Native;

internal static class DisplayApi
{
    public const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;

    public const uint SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x00000020;
    public const uint SDC_VALIDATE = 0x00000040;
    public const uint SDC_APPLY = 0x00000080;
    public const uint SDC_SAVE_TO_DATABASE = 0x00000200;
    public const uint SDC_ALLOW_CHANGES = 0x00000400;

    public const uint DISPLAYCONFIG_PATH_MODE_IDX_INVALID = 0xFFFFFFFF;

    public const uint DEVICE_INFO_GET_TARGET_NAME = 2;
    public const uint DEVICE_INFO_GET_ADAPTER_NAME = 4;
    public const uint DEVICE_INFO_GET_TARGET_PREFERRED_MODE = 6;

    public const int ERROR_SUCCESS = 0;

    [DllImport("user32.dll")]
    public static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    public static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements, [Out] PathInfo[] pathArray,
        ref uint numModeInfoArrayElements, [Out] ModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    public static extern int SetDisplayConfig(
        uint numPathArrayElements, [In] PathInfo[]? pathArray,
        uint numModeInfoArrayElements, [In] ModeInfo[]? modeInfoArray,
        uint flags);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName deviceName);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref TargetPreferredMode preferredMode);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref AdapterName adapterName);
}

public enum Scaling : uint
{
    Identity = 1,
    Centered = 2,
    Stretched = 3,
    AspectRatioCenteredMax = 4,
    Custom = 5,
    Preferred = 128,
}

[StructLayout(LayoutKind.Sequential)]
internal struct Luid
{
    public uint LowPart;
    public int HighPart;
    public readonly bool Equals(Luid o) => LowPart == o.LowPart && HighPart == o.HighPart;
}

[StructLayout(LayoutKind.Sequential)]
internal struct Rational
{
    public uint Numerator;
    public uint Denominator;
    public readonly double AsHz => Denominator == 0 ? 0 : (double)Numerator / Denominator;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PathSourceInfo
{
    public Luid AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PathTargetInfo
{
    public Luid AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint OutputTechnology;
    public uint Rotation;
    public uint Scaling;
    public Rational RefreshRate;
    public uint ScanLineOrdering;
    public int TargetAvailable;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PathInfo
{
    public PathSourceInfo SourceInfo;
    public PathTargetInfo TargetInfo;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct Region2D
{
    public uint Cx;
    public uint Cy;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PointL
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VideoSignalInfo
{
    public ulong PixelRate;
    public Rational HSyncFreq;
    public Rational VSyncFreq;
    public Region2D ActiveSize;
    public Region2D TotalSize;
    public uint VideoStandard;
    public uint ScanLineOrdering;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SourceMode
{
    public uint Width;
    public uint Height;
    public uint PixelFormat;
    public PointL Position;
}

[StructLayout(LayoutKind.Explicit)]
internal struct ModeInfo
{
    [FieldOffset(0)] public uint InfoType;
    [FieldOffset(4)] public uint Id;
    [FieldOffset(8)] public Luid AdapterId;
    [FieldOffset(16)] public VideoSignalInfo TargetMode;
    [FieldOffset(16)] public SourceMode SourceMode;

    public const uint TYPE_SOURCE = 1;
    public const uint TYPE_TARGET = 2;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DeviceInfoHeader
{
    public uint Type;
    public uint Size;
    public Luid AdapterId;
    public uint Id;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct TargetDeviceName
{
    public DeviceInfoHeader Header;
    public uint Flags;
    public uint OutputTechnology;
    public ushort EdidManufactureId;
    public ushort EdidProductCodeId;
    public uint ConnectorInstance;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string MonitorFriendlyDeviceName;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string MonitorDevicePath;
}

[StructLayout(LayoutKind.Sequential)]
internal struct TargetPreferredMode
{
    public DeviceInfoHeader Header;
    public uint Width;
    public uint Height;
    public VideoSignalInfo TargetMode;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct AdapterName
{
    public DeviceInfoHeader Header;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string AdapterDevicePath;
}
