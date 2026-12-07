using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;

namespace SnapSpace.Windows.Native;

public sealed record RawWindowRecord(
    WindowIdentity Identity,
    string Title,
    string ClassName,
    bool IsValidHandle,
    bool IsVisible,
    bool IsIconic,
    bool IsZoomed,
    bool IsCloaked,
    long Style,
    long ExStyle,
    long OwnerHandle,
    bool IsShellOrDesktop,
    PhysicalRect NativeBounds,
    PhysicalRect? VisibleBounds,
    bool DwmSucceeded,
    bool IsElevatedOrInaccessible,
    string MonitorId,
    PhysicalRect? MonitorBounds,
    int ZOrder);

public interface IWindowPlatform
{
    uint CurrentProcessId { get; }

    IReadOnlyList<MonitorInfo> EnumerateMonitors();

    MonitorInfo? GetMonitorForWindow(long handle);

    MonitorInfo? GetMonitorForRect(PhysicalRect rect);

    IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows();

    RawWindowRecord? InspectWindow(long handle);

    bool IsWindowAlive(long handle, int timeoutMs);

    bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError);

    bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError);

    bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError);

    bool TryRestoreWindow(long handle, out int nativeError);

    bool TryGetWindowBounds(
        long handle,
        out PhysicalRect nativeRect,
        out PhysicalRect? visibleRect,
        out bool dwmSucceeded,
        out int nativeError);

    long GetForegroundWindowHandle();

    bool IsSystemAnimationEnabled();

    bool VerifyWindowIdentity(WindowIdentity expected)
    {
        RawWindowRecord? current = InspectWindow(expected.Handle);
        return current is not null && current.IsValidHandle && current.Identity.Matches(expected);
    }

    bool TrySetWindowPosBatch(
        IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates,
        out int nativeError)
    {
        nativeError = 0;
        foreach ((long handle, PhysicalRect nativeRect, SetWindowPosFlags flags) in updates)
        {
            if (!TrySetWindowPos(handle, nativeRect, flags, out nativeError))
                return false;
        }
        return true;
    }

    void InvalidateMonitorCache() { }
}
