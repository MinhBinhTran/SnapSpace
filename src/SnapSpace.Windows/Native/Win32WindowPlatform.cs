using System.Runtime.InteropServices;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;

namespace SnapSpace.Windows.Native;

public sealed class Win32WindowPlatform : IWindowPlatform
{
    private sealed record CachedDisplayMetadata(
        double RefreshRateHz,
        string StableId,
        string FriendlyName,
        DisplayConnectorKind ConnectorKind,
        DisplayOrientation Orientation,
        bool IsDuplicated,
        IReadOnlyList<string>? DuplicatedTargetStableIds);

    private readonly uint excludedProcessId;
    private readonly bool isCurrentProcessElevated;
    private readonly object displayCacheLock = new();
    private Dictionary<string, CachedDisplayMetadata> displayMetadataCache = new(StringComparer.OrdinalIgnoreCase);

    public Win32WindowPlatform(uint? excludedProcessId = null)
    {
        if (IntPtr.Size != 8)
            throw new PlatformNotSupportedException("SnapSpace requires a 64-bit process.");

        // Ensure PerMonitorV2 if the host process did not declare it in a manifest (e.g., test runner).
        _ = NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4));

        this.excludedProcessId = excludedProcessId ?? (uint)Environment.ProcessId;
        isCurrentProcessElevated = QueryCurrentProcessElevation();
    }

    public uint CurrentProcessId => excludedProcessId;

    public IReadOnlyList<MonitorInfo> EnumerateMonitors()
    {
        var monitors = new List<MonitorInfo>();
        NativeMethods.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr _, ref RECT _, IntPtr _) =>
            {
                MonitorInfo? info = ReadMonitorInfo(hMonitor);
                if (info is not null)
                    monitors.Add(info);
                return true;
            },
            IntPtr.Zero);

        return monitors;
    }

    public MonitorInfo? GetMonitorForWindow(long handle)
    {
        if (handle == 0)
            return null;

        IntPtr hMonitor = NativeMethods.MonitorFromWindow(new IntPtr(handle), NativeConstants.MonitorDefaultToNull);
        return hMonitor == IntPtr.Zero ? null : ReadMonitorInfo(hMonitor);
    }

    public MonitorInfo? GetMonitorForRect(PhysicalRect rect)
    {
        if (!rect.IsValid)
            return null;

        var native = new RECT
        {
            Left = rect.Left,
            Top = rect.Top,
            Right = rect.Right,
            Bottom = rect.Bottom
        };

        IntPtr hMonitor = NativeMethods.MonitorFromRect(ref native, NativeConstants.MonitorDefaultToNull);
        return hMonitor == IntPtr.Zero ? null : ReadMonitorInfo(hMonitor);
    }

    public IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows()
    {
        var handles = new List<IntPtr>();
        NativeMethods.EnumWindows(
            (hWnd, _) =>
            {
                handles.Add(hWnd);
                return true;
            },
            IntPtr.Zero);

        IntPtr shellWindow = NativeMethods.GetShellWindow();
        IntPtr desktopWindow = NativeMethods.GetDesktopWindow();
        var records = new List<RawWindowRecord>(handles.Count);

        for (int i = 0; i < handles.Count; i++)
        {
            RawWindowRecord? record = InspectWindowInternal(handles[i], i, shellWindow, desktopWindow);
            if (record is not null)
                records.Add(record);
        }

        return records;
    }

    public RawWindowRecord? InspectWindow(long handle)
    {
        if (handle == 0)
            return null;

        var hWnd = new IntPtr(handle);
        if (!NativeMethods.IsWindow(hWnd))
            return null;

        return InspectWindowInternal(hWnd, 0, NativeMethods.GetShellWindow(), NativeMethods.GetDesktopWindow());
    }

    public bool IsWindowAlive(long handle, int timeoutMs)
    {
        if (handle == 0)
            return false;

        var hWnd = new IntPtr(handle);
        if (!NativeMethods.IsWindow(hWnd))
            return false;

        uint timeout = (uint)Math.Clamp(timeoutMs, 10, 5000);
        IntPtr result = NativeMethods.SendMessageTimeoutW(
            hWnd,
            NativeConstants.WmNull,
            UIntPtr.Zero,
            IntPtr.Zero,
            NativeConstants.SmtoAbortIfHung | NativeConstants.SmtoBlock,
            timeout,
            out _);

        return result != IntPtr.Zero;
    }

    public bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError)
    {
        if (handle == 0)
        {
            placement = default;
            nativeError = 0;
            return false;
        }

        var native = new WINDOWPLACEMENT
        {
            Length = (uint)Marshal.SizeOf<WINDOWPLACEMENT>()
        };

        if (!NativeMethods.GetWindowPlacement(new IntPtr(handle), ref native))
        {
            placement = default;
            nativeError = Marshal.GetLastWin32Error();
            return false;
        }

        placement = new RawWindowPlacement(
            native.Flags,
            native.ShowCmd,
            native.MinPosition.X,
            native.MinPosition.Y,
            native.MaxPosition.X,
            native.MaxPosition.Y,
            native.NormalPosition.Left,
            native.NormalPosition.Top,
            native.NormalPosition.Right,
            native.NormalPosition.Bottom);
        nativeError = 0;
        return true;
    }

    public bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError)
    {
        if (handle == 0)
        {
            nativeError = 0;
            return false;
        }

        var hWnd = new IntPtr(handle);
        uint showCmd = placement.ShowCmd;
        if (showCmd == NativeConstants.SwShowNormal
            && NativeMethods.IsWindowVisible(hWnd)
            && !NativeMethods.IsIconic(hWnd))
        {
            showCmd = NativeConstants.SwShowNoActivate;
        }

        var native = new WINDOWPLACEMENT
        {
            Length = (uint)Marshal.SizeOf<WINDOWPLACEMENT>(),
            Flags = placement.Flags,
            ShowCmd = showCmd,
            MinPosition = new POINT { X = placement.MinX, Y = placement.MinY },
            MaxPosition = new POINT { X = placement.MaxX, Y = placement.MaxY },
            NormalPosition = new RECT
            {
                Left = placement.NormalLeft,
                Top = placement.NormalTop,
                Right = placement.NormalRight,
                Bottom = placement.NormalBottom
            }
        };

        if (!NativeMethods.SetWindowPlacement(hWnd, ref native))
        {
            nativeError = Marshal.GetLastWin32Error();
            return false;
        }

        nativeError = 0;
        return true;
    }

    public bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError)
    {
        if (handle == 0 || !nativeRect.IsValid)
        {
            nativeError = 0;
            return false;
        }

        bool ok = NativeMethods.SetWindowPos(
            new IntPtr(handle),
            IntPtr.Zero,
            nativeRect.Left,
            nativeRect.Top,
            nativeRect.Width,
            nativeRect.Height,
            (uint)flags);

        nativeError = ok ? 0 : Marshal.GetLastWin32Error();
        return ok;
    }

    public bool TryRestoreWindow(long handle, out int nativeError)
    {
        if (handle == 0)
        {
            nativeError = 0;
            return false;
        }

        bool ok = NativeMethods.ShowWindowAsync(new IntPtr(handle), (int)NativeConstants.SwRestore);
        nativeError = ok ? 0 : Marshal.GetLastWin32Error();
        return ok;
    }

    public bool TryGetWindowBounds(
        long handle,
        out PhysicalRect nativeRect,
        out PhysicalRect? visibleRect,
        out bool dwmSucceeded,
        out int nativeError)
    {
        if (handle == 0)
        {
            nativeRect = default;
            visibleRect = null;
            dwmSucceeded = false;
            nativeError = 0;
            return false;
        }

        var hWnd = new IntPtr(handle);
        if (!NativeMethods.GetWindowRect(hWnd, out RECT rawNative))
        {
            nativeRect = default;
            visibleRect = null;
            dwmSucceeded = false;
            nativeError = Marshal.GetLastWin32Error();
            return false;
        }

        nativeRect = ToPhysicalRect(rawNative);
        int hr = NativeMethods.DwmGetWindowAttribute(
            hWnd,
            NativeConstants.DwmwaExtendedFrameBounds,
            out RECT rawVisible,
            Marshal.SizeOf<RECT>());

        if (hr == 0)
        {
            visibleRect = ToPhysicalRect(rawVisible);
            dwmSucceeded = true;
            nativeError = 0;
        }
        else
        {
            visibleRect = null;
            dwmSucceeded = false;
            nativeError = hr;
        }

        return true;
    }

    public long GetForegroundWindowHandle() => NativeMethods.GetForegroundWindow().ToInt64();

    public bool IsSystemAnimationEnabled()
    {
        if (NativeMethods.SystemParametersInfoW(NativeConstants.SpiGetClientAreaAnimation, 0, out bool enabled, 0))
            return enabled;

        return true;
    }

    public bool VerifyWindowIdentity(WindowIdentity expected)
    {
        if (expected.Handle == 0)
            return false;

        var hWnd = new IntPtr(expected.Handle);
        if (!NativeMethods.IsWindow(hWnd))
            return false;

        uint threadId = NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
        if (processId == 0 || processId != expected.ProcessId || threadId != expected.ThreadId)
            return false;

        if (expected.ProcessCreationTimeUtcFileTime is long expectedCreationTime)
        {
            if (processId == (uint)Environment.ProcessId)
            {
                using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
                return currentProcess.StartTime.ToUniversalTime().ToFileTimeUtc() == expectedCreationTime;
            }

            IntPtr hProcess = NativeMethods.OpenProcess(NativeConstants.ProcessQueryLimitedInformation, false, processId);
            if (hProcess == IntPtr.Zero)
                return false;

            try
            {
                if (!NativeMethods.GetProcessTimes(hProcess, out FILETIME created, out _, out _, out _))
                    return false;
                if (created.ToInt64() != expectedCreationTime)
                    return false;
            }
            finally
            {
                NativeMethods.CloseHandle(hProcess);
            }
        }

        return true;
    }

    public bool TrySetWindowPosBatch(
        IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates,
        out int nativeError)
    {
        if (updates.Count == 0)
        {
            nativeError = 0;
            return true;
        }

        if (updates.Count == 1)
            return TrySetWindowPos(updates[0].Handle, updates[0].NativeRect, updates[0].Flags, out nativeError);

        IntPtr hdwp = NativeMethods.BeginDeferWindowPos(updates.Count);
        if (hdwp != IntPtr.Zero)
        {
            bool deferredOk = true;
            foreach ((long handle, PhysicalRect rect, SetWindowPosFlags flags) in updates)
            {
                if (handle == 0 || !rect.IsValid)
                {
                    deferredOk = false;
                    break;
                }

                hdwp = NativeMethods.DeferWindowPos(
                    hdwp,
                    new IntPtr(handle),
                    IntPtr.Zero,
                    rect.Left,
                    rect.Top,
                    rect.Width,
                    rect.Height,
                    (uint)flags);
                if (hdwp == IntPtr.Zero)
                {
                    deferredOk = false;
                    break;
                }
            }

            if (deferredOk && NativeMethods.EndDeferWindowPos(hdwp))
            {
                nativeError = 0;
                return true;
            }
        }

        nativeError = 0;
        foreach ((long handle, PhysicalRect rect, SetWindowPosFlags flags) in updates)
        {
            if (!TrySetWindowPos(handle, rect, flags, out nativeError))
                return false;
        }

        return true;
    }

    public void InvalidateMonitorCache()
    {
        lock (displayCacheLock)
            displayMetadataCache.Clear();
    }

    private RawWindowRecord? InspectWindowInternal(IntPtr hWnd, int zOrder, IntPtr shellWindow, IntPtr desktopWindow)
    {
        bool isValidHandle = NativeMethods.IsWindow(hWnd);
        if (!isValidHandle)
            return null;

        uint threadId = NativeMethods.GetWindowThreadProcessId(hWnd, out uint processId);
        (long? creationTime, bool isElevatedOrInaccessible) = QueryProcessIdentityAndAccess(processId);
        var identity = new WindowIdentity(hWnd.ToInt64(), processId, threadId, creationTime);

        string title = ReadWindowText(hWnd);
        string className = ReadClassName(hWnd);
        bool isVisible = NativeMethods.IsWindowVisible(hWnd);
        bool isIconic = NativeMethods.IsIconic(hWnd);
        bool isZoomed = NativeMethods.IsZoomed(hWnd);
        bool isCloaked = ReadIsCloaked(hWnd);
        long style = NativeMethods.GetWindowLongPtrW(hWnd, NativeConstants.GwlStyle).ToInt64();
        long exStyle = NativeMethods.GetWindowLongPtrW(hWnd, NativeConstants.GwlExStyle).ToInt64();
        long ownerHandle = NativeMethods.GetWindow(hWnd, NativeConstants.GwOwner).ToInt64();
        bool isShellOrDesktop =
            hWnd == shellWindow
            || hWnd == desktopWindow
            || string.Equals(className, "Progman", StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "WorkerW", StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);

        TryGetWindowBounds(
            identity.Handle,
            out PhysicalRect nativeBounds,
            out PhysicalRect? visibleBounds,
            out bool dwmSucceeded,
            out _);

        MonitorInfo? monitor = GetMonitorForWindow(identity.Handle);
        string monitorId = monitor?.Id ?? string.Empty;

        return new RawWindowRecord(
            identity,
            title,
            className,
            isValidHandle,
            isVisible,
            isIconic,
            isZoomed,
            isCloaked,
            style,
            exStyle,
            ownerHandle,
            isShellOrDesktop,
            nativeBounds,
            visibleBounds,
            dwmSucceeded,
            isElevatedOrInaccessible,
            monitorId,
            monitor?.MonitorBounds,
            zOrder);
    }

    private (long? CreationTimeUtcFileTime, bool IsElevatedOrInaccessible) QueryProcessIdentityAndAccess(uint processId)
    {
        if (processId == 0)
            return (null, false);

        if (processId == (uint)Environment.ProcessId)
        {
            using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
            return (currentProcess.StartTime.ToUniversalTime().ToFileTimeUtc(), false);
        }

        IntPtr hProcess = NativeMethods.OpenProcess(NativeConstants.ProcessQueryLimitedInformation, false, processId);
        if (hProcess == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            return (null, error == NativeConstants.ErrorAccessDenied);
        }

        try
        {
            long? creationTime = null;
            if (NativeMethods.GetProcessTimes(hProcess, out FILETIME created, out _, out _, out _))
                creationTime = created.ToInt64();

            bool inaccessible = false;
            if (!isCurrentProcessElevated)
            {
                if (NativeMethods.OpenProcessToken(hProcess, NativeConstants.TokenQuery, out IntPtr hToken))
                {
                    try
                    {
                        if (NativeMethods.GetTokenInformation(
                                hToken,
                                NativeConstants.TokenElevation,
                                out int elevated,
                                sizeof(int),
                                out _))
                        {
                            inaccessible = elevated != 0;
                        }
                    }
                    finally
                    {
                        NativeMethods.CloseHandle(hToken);
                    }
                }
                else if (Marshal.GetLastWin32Error() == NativeConstants.ErrorAccessDenied)
                {
                    inaccessible = true;
                }
            }

            return (creationTime, inaccessible);
        }
        finally
        {
            NativeMethods.CloseHandle(hProcess);
        }
    }

    private static bool QueryCurrentProcessElevation()
    {
        if (!NativeMethods.OpenProcessToken(NativeMethods.GetCurrentProcess(), NativeConstants.TokenQuery, out IntPtr hToken))
            return false;

        try
        {
            return NativeMethods.GetTokenInformation(
                       hToken,
                       NativeConstants.TokenElevation,
                       out int elevated,
                       sizeof(int),
                       out _)
                   && elevated != 0;
        }
        finally
        {
            NativeMethods.CloseHandle(hToken);
        }
    }

    private unsafe MonitorInfo? ReadMonitorInfo(IntPtr hMonitor)
    {
        var mi = new MONITORINFOEXW
        {
            Size = (uint)Marshal.SizeOf<MONITORINFOEXW>()
        };

        if (!NativeMethods.GetMonitorInfoW(hMonitor, ref mi))
            return null;

        string deviceName = new string(mi.DeviceName).TrimEnd('\0');
        PhysicalRect monitorBounds = ToPhysicalRect(mi.Monitor);
        PhysicalRect workArea = ToPhysicalRect(mi.Work);
        bool isPrimary = (mi.Flags & NativeConstants.MonitorInfoFlagPrimary) != 0;

        DpiScale dpi = DpiScale.Standard;
        if (NativeMethods.GetDpiForMonitor(hMonitor, NativeConstants.MdtEffectiveDpi, out uint dpiX, out uint dpiY) == 0
            && dpiX > 0
            && dpiY > 0)
        {
            dpi = new DpiScale((int)dpiX, (int)dpiY);
        }
        else
        {
            uint systemDpi = NativeMethods.GetDpiForSystem();
            if (systemDpi > 0)
                dpi = new DpiScale((int)systemDpi, (int)systemDpi);
        }

        string id = string.IsNullOrWhiteSpace(deviceName)
            ? $"MON:{monitorBounds.Left},{monitorBounds.Top},{monitorBounds.Width}x{monitorBounds.Height}"
            : deviceName;

        CachedDisplayMetadata meta = GetOrQueryDisplayMetadata(deviceName, monitorBounds);
        return new MonitorInfo(
            id,
            deviceName,
            isPrimary,
            monitorBounds,
            workArea,
            dpi,
            meta.RefreshRateHz,
            meta.StableId,
            meta.FriendlyName,
            meta.ConnectorKind,
            meta.Orientation,
            meta.IsDuplicated,
            meta.DuplicatedTargetStableIds);
    }

    private CachedDisplayMetadata GetOrQueryDisplayMetadata(string deviceName, PhysicalRect monitorBounds)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            DisplayOrientation fallbackOri = monitorBounds.Height > monitorBounds.Width
                ? DisplayOrientation.Portrait
                : DisplayOrientation.Landscape;
            return new CachedDisplayMetadata(
                60.0,
                $"MON:{monitorBounds.Left},{monitorBounds.Top},{monitorBounds.Width}x{monitorBounds.Height}",
                "Display",
                DisplayConnectorKind.Unknown,
                fallbackOri,
                false,
                null);
        }

        lock (displayCacheLock)
        {
            if (displayMetadataCache.TryGetValue(deviceName, out CachedDisplayMetadata? cached))
                return cached;

            if (displayMetadataCache.Count == 0)
                PopulateDisplayConfigMetadataLocked(displayMetadataCache);

            if (displayMetadataCache.TryGetValue(deviceName, out cached))
                return cached;

            (double fallbackHz, DisplayOrientation fallbackOrientation) = QueryEnumDisplaySettingsFallback(deviceName, monitorBounds);
            var fallbackMeta = new CachedDisplayMetadata(
                fallbackHz,
                $"GDI:{deviceName}:{monitorBounds.Width}x{monitorBounds.Height}",
                deviceName,
                DisplayConnectorKind.Unknown,
                fallbackOrientation,
                false,
                null);
            displayMetadataCache[deviceName] = fallbackMeta;
            return fallbackMeta;
        }
    }

    private static unsafe void PopulateDisplayConfigMetadataLocked(Dictionary<string, CachedDisplayMetadata> cache)
    {
        try
        {
            if (NativeMethods.GetDisplayConfigBufferSizes(
                    NativeConstants.QdcOnlyActivePaths,
                    out uint pathCount,
                    out uint modeCount) != 0
                || pathCount == 0)
            {
                return;
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            if (NativeMethods.QueryDisplayConfig(
                    NativeConstants.QdcOnlyActivePaths,
                    ref pathCount,
                    paths,
                    ref modeCount,
                    modes,
                    IntPtr.Zero) != 0)
            {
                return;
            }

            var byGdiSource = new Dictionary<string, List<(DISPLAYCONFIG_PATH_INFO Path, string StableId, string Friendly, DisplayConnectorKind Connector, double Hz, DisplayOrientation Orientation)>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < pathCount; i++)
            {
                DISPLAYCONFIG_PATH_INFO path = paths[i];

                var srcName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
                {
                    Header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        Type = NativeConstants.DisplayConfigDeviceInfoGetSourceName,
                        Size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                        AdapterId = path.SourceInfo.AdapterId,
                        Id = path.SourceInfo.Id
                    }
                };

                if (NativeMethods.DisplayConfigGetDeviceInfo(ref srcName) != 0)
                    continue;

                string gdiName = new string(srcName.ViewGdiDeviceName).TrimEnd('\0');
                if (string.IsNullOrWhiteSpace(gdiName))
                    continue;

                double hz = 60.0;
                DISPLAYCONFIG_RATIONAL rate = path.TargetInfo.RefreshRate;
                if (rate.Denominator != 0 && rate.Numerator != 0)
                {
                    double rawHz = (double)rate.Numerator / rate.Denominator;
                    if (rawHz >= 24.0 && rawHz <= 480.0)
                        hz = Math.Round(rawHz, 2);
                }

                DisplayOrientation orientation = path.TargetInfo.Rotation switch
                {
                    NativeConstants.RotationRotate90 => DisplayOrientation.Portrait,
                    NativeConstants.RotationRotate180 => DisplayOrientation.LandscapeFlipped,
                    NativeConstants.RotationRotate270 => DisplayOrientation.PortraitFlipped,
                    _ => DisplayOrientation.Landscape
                };

                var tgtName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
                {
                    Header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        Type = NativeConstants.DisplayConfigDeviceInfoGetTargetName,
                        Size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                        AdapterId = path.TargetInfo.AdapterId,
                        Id = path.TargetInfo.Id
                    }
                };

                string friendly = gdiName;
                string stableId = $"GDI:{gdiName}";
                DisplayConnectorKind connector = MapConnectorKind(path.TargetInfo.OutputTechnology);

                if (NativeMethods.DisplayConfigGetDeviceInfo(ref tgtName) == 0)
                {
                    string f = new string(tgtName.MonitorFriendlyDeviceName).TrimEnd('\0').Trim();
                    if (!string.IsNullOrWhiteSpace(f))
                        friendly = f;

                    if (connector == DisplayConnectorKind.Unknown)
                        connector = MapConnectorKind(tgtName.OutputTechnology);

                    string devPath = new string(tgtName.MonitorDevicePath).TrimEnd('\0').Trim();
                    stableId = BuildStableTargetId(devPath, tgtName.EdidManufactureId, tgtName.EdidProductCodeId, tgtName.ConnectorInstance, friendly, gdiName);
                }

                if (!byGdiSource.TryGetValue(gdiName, out var list))
                {
                    list = new List<(DISPLAYCONFIG_PATH_INFO, string, string, DisplayConnectorKind, double, DisplayOrientation)>();
                    byGdiSource[gdiName] = list;
                }
                list.Add((path, stableId, friendly, connector, hz, orientation));
            }

            foreach ((string gdiName, var entries) in byGdiSource)
            {
                var primaryEntry = entries[0];
                bool isDuplicated = entries.Count >= 2;
                IReadOnlyList<string>? dupIds = isDuplicated
                    ? entries.Select(e => e.StableId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                    : null;

                cache[gdiName] = new CachedDisplayMetadata(
                    primaryEntry.Hz,
                    primaryEntry.StableId,
                    primaryEntry.Friendly,
                    primaryEntry.Connector,
                    primaryEntry.Orientation,
                    isDuplicated,
                    dupIds);
            }
        }
        catch
        {
            // Safe fallback to EnumDisplaySettingsExW / 60 Hz.
        }
    }

    private static string BuildStableTargetId(
        string monitorDevicePath,
        ushort mfgId,
        ushort prodId,
        uint connectorInstance,
        string friendly,
        string gdiName)
    {
        if (!string.IsNullOrWhiteSpace(monitorDevicePath))
        {
            // Extract stable PNP+Instance segment from \\?\DISPLAY#<PNP>#<INST>#{GUID}
            int idx = monitorDevicePath.IndexOf("DISPLAY#", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string sub = monitorDevicePath[idx..];
                int guidIdx = sub.IndexOf("#{", StringComparison.Ordinal);
                if (guidIdx > 0)
                    sub = sub[..guidIdx];
                return sub.ToUpperInvariant();
            }

            return monitorDevicePath.ToUpperInvariant();
        }

        if (mfgId != 0 || prodId != 0)
            return $"EDID:{mfgId:X4}-{prodId:X4}:{connectorInstance}";

        return !string.IsNullOrWhiteSpace(friendly) && !string.Equals(friendly, gdiName, StringComparison.OrdinalIgnoreCase)
            ? $"NAME:{friendly}"
            : $"GDI:{gdiName}";
    }

    private static DisplayConnectorKind MapConnectorKind(uint outputTechnology) =>
        outputTechnology switch
        {
            NativeConstants.OutputTechnologyInternal
                or NativeConstants.OutputTechnologyLvds
                or NativeConstants.OutputTechnologyDisplayPortEmbedded
                or NativeConstants.OutputTechnologyUdiEmbedded => DisplayConnectorKind.Internal,
            NativeConstants.OutputTechnologyOther => DisplayConnectorKind.Unknown,
            _ => DisplayConnectorKind.External
        };

    private static (double RefreshRateHz, DisplayOrientation Orientation) QueryEnumDisplaySettingsFallback(
        string deviceName,
        PhysicalRect monitorBounds)
    {
        var dm = new DEVMODEW
        {
            dmSize = (ushort)Marshal.SizeOf<DEVMODEW>()
        };
        if (NativeMethods.EnumDisplaySettingsExW(deviceName, NativeConstants.EnumCurrentSettings, ref dm, 0))
        {
            double hz = dm.dmDisplayFrequency >= 24 && dm.dmDisplayFrequency <= 480
                ? dm.dmDisplayFrequency
                : 60.0;
            DisplayOrientation ori = dm.dmDisplayOrientation switch
            {
                1 => DisplayOrientation.Portrait,
                2 => DisplayOrientation.LandscapeFlipped,
                3 => DisplayOrientation.PortraitFlipped,
                _ => monitorBounds.Height > monitorBounds.Width ? DisplayOrientation.Portrait : DisplayOrientation.Landscape
            };
            return (hz, ori);
        }

        DisplayOrientation boundsOri = monitorBounds.Height > monitorBounds.Width
            ? DisplayOrientation.Portrait
            : DisplayOrientation.Landscape;
        return (60.0, boundsOri);
    }

    private static unsafe string ReadWindowText(IntPtr hWnd)
    {
        int length = NativeMethods.GetWindowTextLengthW(hWnd);
        if (length <= 0)
            return string.Empty;

        int bufferSize = Math.Min(length + 1, 512);
        char* buffer = stackalloc char[bufferSize];
        int copied = NativeMethods.GetWindowTextW(hWnd, buffer, bufferSize);
        return copied > 0 ? new string(buffer, 0, copied) : string.Empty;
    }

    private static unsafe string ReadClassName(IntPtr hWnd)
    {
        const int bufferSize = 256;
        char* buffer = stackalloc char[bufferSize];
        int copied = NativeMethods.GetClassNameW(hWnd, buffer, bufferSize);
        return copied > 0 ? new string(buffer, 0, copied) : string.Empty;
    }

    private static bool ReadIsCloaked(IntPtr hWnd)
    {
        int hr = NativeMethods.DwmGetWindowAttribute(
            hWnd,
            NativeConstants.DwmwaCloaked,
            out int cloaked,
            sizeof(int));
        return hr == 0 && cloaked != 0;
    }

    private static PhysicalRect ToPhysicalRect(in RECT rect) =>
        new(rect.Left, rect.Top, rect.Right, rect.Bottom);
}
