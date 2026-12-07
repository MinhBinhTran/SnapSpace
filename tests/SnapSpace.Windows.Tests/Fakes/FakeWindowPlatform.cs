using System.Collections.Concurrent;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Tests.Fakes;

internal sealed class FakeWindowState
{
    public WindowIdentity Identity { get; set; }
    public string Title { get; set; } = "App Window";
    public string ClassName { get; set; } = "FakeWindowClass";
    public bool IsValidHandle { get; set; } = true;
    public bool IsVisible { get; set; } = true;
    public bool IsIconic { get; set; }
    public bool IsZoomed { get; set; }
    public bool IsCloaked { get; set; }
    public long Style { get; set; } = NativeConstants.WsCaption | NativeConstants.WsThickFrame;
    public long ExStyle { get; set; }
    public long OwnerHandle { get; set; }
    public bool IsShellOrDesktop { get; set; }
    public PhysicalRect NativeBounds { get; set; } = new(92, 100, 908, 708);
    public FrameOffsets Offsets { get; set; } = new(8, 0, 8, 8);
    public bool DwmSucceeded { get; set; } = true;
    public bool IsElevatedOrInaccessible { get; set; }
    public string MonitorId { get; set; } = @"\\.\DISPLAY1";
    public int ZOrder { get; set; }
    public bool IsAlive { get; set; } = true;
    public int? MinWidth { get; set; }
    public int? MinHeight { get; set; }
    public int SetWindowPosDelayMs { get; set; }
    public int SetWindowPosCalls { get; set; }
    public int SetWindowPlacementCalls { get; set; }
    public SetWindowPosFlags LastSetWindowPosFlags { get; set; }
    public RawWindowPlacement Placement { get; set; } = new(0, NativeConstants.SwShowNormal, -1, -1, -1, -1, 92, 100, 908, 708);
    public Func<PhysicalRect, FrameOffsets>? OffsetsForMonitor { get; set; }
}

internal sealed class FakeWindowPlatform : IWindowPlatform
{
    private readonly ConcurrentDictionary<long, FakeWindowState> windows = new();
    private readonly List<MonitorInfo> monitors = new();
    private int activeOperations;
    private int maxConcurrentOperations;

    public FakeWindowPlatform(uint currentProcessId = 1000)
    {
        CurrentProcessId = currentProcessId;
        monitors.Add(new MonitorInfo(
            @"\\.\DISPLAY1",
            @"\\.\DISPLAY1",
            true,
            new PhysicalRect(0, 0, 2560, 1440),
            new PhysicalRect(0, 0, 2560, 1400),
            DpiScale.Standard));
    }

    public uint CurrentProcessId { get; }
    public long ForegroundWindowHandle { get; set; } = 99999;
    public bool SystemAnimationEnabled { get; set; } = true;
    public int InvalidateMonitorCacheCalls { get; private set; }
    public int BatchSetWindowPosCalls { get; private set; }
    public bool SimulateBatchFailure { get; set; }

    public bool VerifyWindowIdentity(WindowIdentity expected) =>
        windows.TryGetValue(expected.Handle, out FakeWindowState? w)
        && w.IsValidHandle
        && w.Identity.Matches(expected);

    public bool TrySetWindowPosBatch(
        IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates,
        out int nativeError)
    {
        BatchSetWindowPosCalls++;
        if (SimulateBatchFailure)
        {
            nativeError = 5;
            return false;
        }

        nativeError = 0;
        foreach ((long handle, PhysicalRect rect, SetWindowPosFlags flags) in updates)
        {
            if (!TrySetWindowPos(handle, rect, flags, out nativeError))
                return false;
        }
        return true;
    }

    public void InvalidateMonitorCache() => InvalidateMonitorCacheCalls++;
    public int MaxConcurrentOperations => maxConcurrentOperations;

    public void SetMonitors(params MonitorInfo[] newMonitors)
    {
        monitors.Clear();
        monitors.AddRange(newMonitors);
    }

    public void AddOrUpdateWindow(FakeWindowState window) => windows[window.Identity.Handle] = window;

    public void RemoveWindow(long handle) => windows.TryRemove(handle, out _);

    public IReadOnlyList<MonitorInfo> EnumerateMonitors() => monitors.ToArray();

    public MonitorInfo? GetMonitorForWindow(long handle) =>
        windows.TryGetValue(handle, out FakeWindowState? w)
            ? monitors.FirstOrDefault(m => string.Equals(m.Id, w.MonitorId, StringComparison.OrdinalIgnoreCase))
            : null;

    public MonitorInfo? GetMonitorForRect(PhysicalRect rect)
    {
        MonitorInfo? best = null;
        long bestArea = -1;
        foreach (MonitorInfo m in monitors)
        {
            if (!m.MonitorBounds.Intersects(rect))
                continue;

            int left = Math.Max(m.MonitorBounds.Left, rect.Left);
            int top = Math.Max(m.MonitorBounds.Top, rect.Top);
            int right = Math.Min(m.MonitorBounds.Right, rect.Right);
            int bottom = Math.Min(m.MonitorBounds.Bottom, rect.Bottom);
            long area = Math.Max(0L, (long)right - left) * Math.Max(0L, (long)bottom - top);
            if (area > bestArea)
            {
                bestArea = area;
                best = m;
            }
        }

        return best;
    }

    public IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows() =>
        windows.Values
            .OrderBy(w => w.ZOrder)
            .Select(ToRecord)
            .ToArray();

    public RawWindowRecord? InspectWindow(long handle) =>
        windows.TryGetValue(handle, out FakeWindowState? w) && w.IsValidHandle ? ToRecord(w) : null;

    public bool IsWindowAlive(long handle, int timeoutMs) =>
        windows.TryGetValue(handle, out FakeWindowState? w) && w.IsValidHandle && w.IsAlive;

    public bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError)
    {
        if (!windows.TryGetValue(handle, out FakeWindowState? w) || !w.IsValidHandle)
        {
            placement = default;
            nativeError = 1400;
            return false;
        }

        if (w.IsElevatedOrInaccessible)
        {
            placement = default;
            nativeError = NativeConstants.ErrorAccessDenied;
            return false;
        }

        placement = w.Placement;
        nativeError = 0;
        return true;
    }

    public bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError)
    {
        if (!windows.TryGetValue(handle, out FakeWindowState? w) || !w.IsValidHandle)
        {
            nativeError = 1400;
            return false;
        }

        if (w.IsElevatedOrInaccessible)
        {
            nativeError = NativeConstants.ErrorAccessDenied;
            return false;
        }

        w.SetWindowPlacementCalls++;
        w.Placement = placement;
        w.IsZoomed = placement.ShowCmd == NativeConstants.SwShowMaximized;
        w.IsIconic = placement.ShowCmd == NativeConstants.SwShowMinimized;
        if (!w.IsZoomed && !w.IsIconic)
        {
            int width = placement.NormalRight - placement.NormalLeft;
            int height = placement.NormalBottom - placement.NormalTop;
            if (w.MinWidth.HasValue && width < w.MinWidth.Value)
                width = w.MinWidth.Value;
            if (w.MinHeight.HasValue && height < w.MinHeight.Value)
                height = w.MinHeight.Value;

            w.NativeBounds = new PhysicalRect(
                placement.NormalLeft,
                placement.NormalTop,
                placement.NormalLeft + width,
                placement.NormalTop + height);
        }

        nativeError = 0;
        return true;
    }

    public bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError)
    {
        int concurrent = Interlocked.Increment(ref activeOperations);
        UpdateMaxConcurrency(concurrent);
        try
        {
            if (!windows.TryGetValue(handle, out FakeWindowState? w) || !w.IsValidHandle)
            {
                nativeError = 1400;
                return false;
            }

            if (w.SetWindowPosDelayMs > 0)
                Thread.Sleep(w.SetWindowPosDelayMs);

            if (w.IsElevatedOrInaccessible)
            {
                nativeError = NativeConstants.ErrorAccessDenied;
                return false;
            }

            w.SetWindowPosCalls++;
            w.LastSetWindowPosFlags = flags;

            int width = nativeRect.Width;
            int height = nativeRect.Height;
            if (w.MinWidth.HasValue && width < w.MinWidth.Value)
                width = w.MinWidth.Value;
            if (w.MinHeight.HasValue && height < w.MinHeight.Value)
                height = w.MinHeight.Value;

            w.NativeBounds = new PhysicalRect(nativeRect.Left, nativeRect.Top, nativeRect.Left + width, nativeRect.Top + height);

            MonitorInfo? monitor = GetMonitorForRect(w.NativeBounds);
            if (monitor is not null)
                w.MonitorId = monitor.Id;

            if (w.OffsetsForMonitor is not null)
                w.Offsets = w.OffsetsForMonitor(w.NativeBounds);

            if (!w.IsZoomed)
            {
                w.Placement = w.Placement with
                {
                    NormalLeft = w.NativeBounds.Left,
                    NormalTop = w.NativeBounds.Top,
                    NormalRight = w.NativeBounds.Right,
                    NormalBottom = w.NativeBounds.Bottom
                };
            }

            nativeError = 0;
            return true;
        }
        finally
        {
            Interlocked.Decrement(ref activeOperations);
        }
    }

    public bool TryRestoreWindow(long handle, out int nativeError)
    {
        if (!windows.TryGetValue(handle, out FakeWindowState? w) || !w.IsValidHandle)
        {
            nativeError = 1400;
            return false;
        }

        w.IsZoomed = false;
        w.IsIconic = false;
        w.Placement = w.Placement with { ShowCmd = NativeConstants.SwShowNormal };
        nativeError = 0;
        return true;
    }

    public bool TryGetWindowBounds(
        long handle,
        out PhysicalRect nativeRect,
        out PhysicalRect? visibleRect,
        out bool dwmSucceeded,
        out int nativeError)
    {
        if (!windows.TryGetValue(handle, out FakeWindowState? w) || !w.IsValidHandle)
        {
            nativeRect = default;
            visibleRect = null;
            dwmSucceeded = false;
            nativeError = 1400;
            return false;
        }

        nativeRect = w.NativeBounds;
        dwmSucceeded = w.DwmSucceeded;
        visibleRect = w.DwmSucceeded ? w.Offsets.ToVisibleFromNative(w.NativeBounds) : null;
        nativeError = 0;
        return true;
    }

    public long GetForegroundWindowHandle() => ForegroundWindowHandle;

    public bool IsSystemAnimationEnabled() => SystemAnimationEnabled;

    private RawWindowRecord ToRecord(FakeWindowState w)
    {
        MonitorInfo? monitor = monitors.FirstOrDefault(m => string.Equals(m.Id, w.MonitorId, StringComparison.OrdinalIgnoreCase));
        PhysicalRect? visible = w.DwmSucceeded ? w.Offsets.ToVisibleFromNative(w.NativeBounds) : null;
        return new RawWindowRecord(
            w.Identity,
            w.Title,
            w.ClassName,
            w.IsValidHandle,
            w.IsVisible,
            w.IsIconic,
            w.IsZoomed,
            w.IsCloaked,
            w.Style,
            w.ExStyle,
            w.OwnerHandle,
            w.IsShellOrDesktop,
            w.NativeBounds,
            visible,
            w.DwmSucceeded,
            w.IsElevatedOrInaccessible,
            w.MonitorId,
            monitor?.MonitorBounds,
            w.ZOrder);
    }

    private void UpdateMaxConcurrency(int current)
    {
        while (true)
        {
            int observed = maxConcurrentOperations;
            if (current <= observed)
                return;
            if (Interlocked.CompareExchange(ref maxConcurrentOperations, current, observed) == observed)
                return;
        }
    }
}
