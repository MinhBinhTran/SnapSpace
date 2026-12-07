using System.Runtime.InteropServices;

namespace SnapSpace.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
internal struct POINT
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct WINDOWPLACEMENT
{
    public uint Length;
    public uint Flags;
    public uint ShowCmd;
    public POINT MinPosition;
    public POINT MaxPosition;
    public RECT NormalPosition;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct MONITORINFOEXW
{
    public uint Size;
    public RECT Monitor;
    public RECT Work;
    public uint Flags;
    public fixed char DeviceName[32];
}

[StructLayout(LayoutKind.Sequential)]
internal struct FILETIME
{
    public uint LowDateTime;
    public uint HighDateTime;

    public long ToInt64() => ((long)HighDateTime << 32) | LowDateTime;
}

[Flags]
public enum SetWindowPosFlags : uint
{
    None = 0,
    NoSize = 0x0001,
    NoMove = 0x0002,
    NoZOrder = 0x0004,
    NoActivate = 0x0010,
    NoOwnerZOrder = 0x0200,
    AsyncWindowPos = 0x4000
}

public readonly record struct RawWindowPlacement(
    uint Flags,
    uint ShowCmd,
    int MinX,
    int MinY,
    int MaxX,
    int MaxY,
    int NormalLeft,
    int NormalTop,
    int NormalRight,
    int NormalBottom);

internal static class NativeConstants
{
    public const int GwlStyle = -16;
    public const int GwlExStyle = -20;

    public const long WsCaption = 0x00C0_0000L;
    public const long WsThickFrame = 0x0004_0000L;
    public const long WsMaximizeBox = 0x0001_0000L;

    public const long WsExToolWindow = 0x0000_0080L;
    public const long WsExTransparent = 0x0000_0020L;
    public const long WsExAppWindow = 0x0004_0000L;
    public const long WsExNoActivate = 0x0800_0000L;

    public const uint GwOwner = 4;

    public const int WmHotkey = 0x0312;

    public const uint EventSystemMoveSizeStart = 0x000A;
    public const uint EventSystemMoveSizeEnd = 0x000B;
    public const uint EventObjectDestroy = 0x8001;
    public const uint WinEventOutOfContext = 0x0000;
    public const uint WinEventSkipOwnProcess = 0x0002;

    public const int VkShift = 0x10;
    public const int VkEscape = 0x1B;

    public const uint SpiGetClientAreaAnimation = 0x1042;
    public const int ErrorHotkeyAlreadyRegistered = 1409;

    public const uint SwShowNormal = 1;
    public const uint SwShowMinimized = 2;
    public const uint SwShowMaximized = 3;
    public const uint SwShowNoActivate = 4;
    public const uint SwRestore = 9;

    public const uint MonitorDefaultToNull = 0;
    public const uint MonitorInfoFlagPrimary = 1;

    public const int DwmwaExtendedFrameBounds = 9;
    public const int DwmwaCloaked = 14;

    public const int MdtEffectiveDpi = 0;

    public const uint WmNull = 0x0000;
    public const uint SmtoBlock = 0x0001;
    public const uint SmtoAbortIfHung = 0x0002;

    public const uint ProcessQueryLimitedInformation = 0x1000;
    public const uint TokenQuery = 0x0008;
    public const int TokenElevation = 20;

    public const int ErrorAccessDenied = 5;

    public const int EnumCurrentSettings = -1;
    public const uint QdcOnlyActivePaths = 0x00000002;
    public const int DisplayConfigDeviceInfoGetSourceName = 1;
    public const int DisplayConfigDeviceInfoGetTargetName = 2;

    public const uint OutputTechnologyOther = 0xFFFFFFFF;
    public const uint OutputTechnologyHd15 = 0;
    public const uint OutputTechnologySvideo = 1;
    public const uint OutputTechnologyCompositeVideo = 2;
    public const uint OutputTechnologyComponentVideo = 3;
    public const uint OutputTechnologyDvi = 4;
    public const uint OutputTechnologyHdmi = 5;
    public const uint OutputTechnologyLvds = 6;
    public const uint OutputTechnologyDjpn = 8;
    public const uint OutputTechnologySdi = 9;
    public const uint OutputTechnologyDisplayPortExternal = 10;
    public const uint OutputTechnologyDisplayPortEmbedded = 11;
    public const uint OutputTechnologyUdiExternal = 12;
    public const uint OutputTechnologyUdiEmbedded = 13;
    public const uint OutputTechnologyInternal = 0x80000000;

    public const uint RotationIdentity = 1;
    public const uint RotationRotate90 = 2;
    public const uint RotationRotate180 = 3;
    public const uint RotationRotate270 = 4;

    public const uint CreateWaitableTimerManualReset = 0x00000001;
    public const uint CreateWaitableTimerHighResolution = 0x00000002;
    public const uint TimerAllAccess = 0x001F0003;
    public const uint WaitObject0 = 0x00000000;
    public const uint Infinite = 0xFFFFFFFF;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct DEVMODEW
{
    public fixed char dmDeviceName[32];
    public ushort dmSpecVersion;
    public ushort dmDriverVersion;
    public ushort dmSize;
    public ushort dmDriverExtra;
    public uint dmFields;
    public int dmPositionX;
    public int dmPositionY;
    public uint dmDisplayOrientation;
    public uint dmDisplayFixedOutput;
    public short dmColor;
    public short dmDuplex;
    public short dmYResolution;
    public short dmTTOption;
    public short dmCollate;
    public fixed char dmFormName[32];
    public ushort dmLogPixels;
    public uint dmBitsPerPel;
    public uint dmPelsWidth;
    public uint dmPelsHeight;
    public uint dmDisplayFlags;
    public uint dmDisplayFrequency;
    public uint dmICMMethod;
    public uint dmICMIntent;
    public uint dmMediaType;
    public uint dmDitherType;
    public uint dmReserved1;
    public uint dmReserved2;
    public uint dmPanningWidth;
    public uint dmPanningHeight;
}

[StructLayout(LayoutKind.Sequential)]
internal struct LUID
{
    public uint LowPart;
    public int HighPart;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_RATIONAL
{
    public uint Numerator;
    public uint Denominator;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_SOURCE_INFO
{
    public LUID AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_TARGET_INFO
{
    public LUID AdapterId;
    public uint Id;
    public uint ModeInfoIdx;
    public uint OutputTechnology;
    public uint Rotation;
    public uint Scaling;
    public DISPLAYCONFIG_RATIONAL RefreshRate;
    public uint ScanLineOrdering;
    public int TargetAvailable;
    public uint StatusFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_PATH_INFO
{
    public DISPLAYCONFIG_PATH_SOURCE_INFO SourceInfo;
    public DISPLAYCONFIG_PATH_TARGET_INFO TargetInfo;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DISPLAYCONFIG_MODE_INFO
{
    public uint InfoType;
    public uint Id;
    public LUID AdapterId;
    public fixed byte Data[48];
}

[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAYCONFIG_DEVICE_INFO_HEADER
{
    public int Type;
    public uint Size;
    public LUID AdapterId;
    public uint Id;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER Header;
    public fixed char ViewGdiDeviceName[32];
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct DISPLAYCONFIG_TARGET_DEVICE_NAME
{
    public DISPLAYCONFIG_DEVICE_INFO_HEADER Header;
    public uint Flags;
    public uint OutputTechnology;
    public ushort EdidManufactureId;
    public ushort EdidProductCodeId;
    public uint ConnectorInstance;
    public fixed char MonitorFriendlyDeviceName[64];
    public fixed char MonitorDevicePath[128];
}
