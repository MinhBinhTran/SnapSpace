using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Interaction;

public sealed record DragTickResult(
    bool ShowOverlay,
    MonitorInfo? OverlayMonitor,
    ComputedLayout? OverlayLayout,
    int? HoveredZoneIndex,
    bool Cancelled);

public sealed record DragEndResult(
    bool ShouldPlace,
    WindowIdentity? TargetWindow,
    MonitorInfo? TargetMonitor,
    LayoutZone? TargetZone,
    string CancelReason);

public sealed class DragSessionStateMachine
{
    private const int GapHitMarginPx = 24;

    private bool isActive;
    private WindowIdentity window;
    private int baselineWidth;
    private int baselineHeight;
    private DpiScale baselineDpi;
    private bool isResize;
    private bool cancelled;
    private bool wasOverlayShowing;
    private MonitorInfo? lastMonitor;
    private ComputedLayout? lastLayout;
    private LayoutZone? lastHoveredZone;

    public bool IsActive => isActive;
    public bool IsResize => isResize;
    public bool IsCancelled => cancelled;
    public WindowIdentity ActiveWindow => window;

    public void Start(WindowIdentity targetWindow, PhysicalRect startNativeBounds, DpiScale? startMonitorDpi = null)
    {
        isActive = targetWindow.Handle != 0 && startNativeBounds.IsValid;
        window = targetWindow;
        baselineWidth = startNativeBounds.IsValid ? startNativeBounds.Width : 0;
        baselineHeight = startNativeBounds.IsValid ? startNativeBounds.Height : 0;
        baselineDpi = startMonitorDpi is { IsValid: true } dpi ? dpi : DpiScale.Standard;
        isResize = false;
        cancelled = !isActive;
        wasOverlayShowing = false;
        lastMonitor = null;
        lastLayout = null;
        lastHoveredZone = null;
    }

    public DragTickResult Tick(
        int cursorX,
        int cursorY,
        PhysicalRect currentNativeBounds,
        bool isShiftDown,
        bool isEscDown,
        MonitorInfo? cursorMonitor,
        ComputedLayout? monitorLayout,
        DpiScale? currentWindowDpi = null)
    {
        if (!isActive || cancelled)
            return new DragTickResult(false, null, null, null, true);

        if (currentNativeBounds.IsValid)
        {
            int curW = currentNativeBounds.Width;
            int curH = currentNativeBounds.Height;

            if (curW != baselineWidth || curH != baselineHeight)
            {
                if (currentWindowDpi is { IsValid: true } newDpi
                    && (newDpi.DpiX != baselineDpi.DpiX || newDpi.DpiY != baselineDpi.DpiY)
                    && IsExpectedDpiScaleChange(baselineWidth, baselineHeight, baselineDpi, curW, curH, newDpi))
                {
                    baselineDpi = newDpi;
                    baselineWidth = curW;
                    baselineHeight = curH;
                }
                else
                {
                    isResize = true;
                    wasOverlayShowing = false;
                    lastHoveredZone = null;
                    return new DragTickResult(false, null, null, null, false);
                }
            }
            else if (currentWindowDpi is { IsValid: true } sameSizeNewDpi)
            {
                baselineDpi = sameSizeNewDpi;
            }
        }

        if (isResize)
            return new DragTickResult(false, null, null, null, false);

        if (isEscDown)
        {
            cancelled = true;
            wasOverlayShowing = false;
            lastHoveredZone = null;
            return new DragTickResult(false, null, null, null, true);
        }

        if (!isShiftDown || cursorMonitor is null || monitorLayout is null || monitorLayout.Zones.Count == 0)
        {
            wasOverlayShowing = false;
            lastHoveredZone = null;
            return new DragTickResult(false, null, null, null, false);
        }

        wasOverlayShowing = true;
        lastMonitor = cursorMonitor;
        lastLayout = monitorLayout;
        lastHoveredZone = HitTestZone(cursorX, cursorY, monitorLayout);

        return new DragTickResult(true, cursorMonitor, monitorLayout, lastHoveredZone?.Index, false);
    }

    public void OnWindowDestroyed(long handle)
    {
        if (isActive && window.Handle == handle)
        {
            cancelled = true;
            wasOverlayShowing = false;
            lastHoveredZone = null;
        }
    }

    public void OnTopologyChanged()
    {
        if (isActive)
        {
            cancelled = true;
            wasOverlayShowing = false;
            lastHoveredZone = null;
        }
    }

    public DragEndResult EndWithFinalSample(
        int cursorX,
        int cursorY,
        PhysicalRect currentNativeBounds,
        bool isShiftDownAtEnd,
        bool isEscDownAtEnd,
        MonitorInfo? cursorMonitor,
        ComputedLayout? monitorLayout,
        DpiScale? currentWindowDpi = null)
    {
        if (!isActive)
            return new DragEndResult(false, null, null, null, "No active drag session.");

        _ = Tick(
            cursorX,
            cursorY,
            currentNativeBounds,
            isShiftDownAtEnd,
            isEscDownAtEnd,
            cursorMonitor,
            monitorLayout,
            currentWindowDpi);

        return End(isShiftDownAtEnd);
    }

    public DragEndResult End(bool isShiftDownAtEnd)
    {
        if (!isActive)
            return new DragEndResult(false, null, null, null, "No active drag session.");

        WindowIdentity target = window;
        MonitorInfo? monitor = lastMonitor;
        LayoutZone? zone = lastHoveredZone;
        bool canPlace = !cancelled && !isResize && wasOverlayShowing && isShiftDownAtEnd && monitor is not null && zone is not null;

        string reason = canPlace
            ? "Valid Shift-drag drop."
            : cancelled
                ? "Drag cancelled."
                : isResize
                    ? "Window resize does not trigger zone placement."
                    : !isShiftDownAtEnd || !wasOverlayShowing
                        ? "Shift was not held at drop."
                        : "Cursor was not over a valid zone.";

        Reset();
        return canPlace
            ? new DragEndResult(true, target, monitor, zone, reason)
            : new DragEndResult(false, null, null, null, reason);
    }

    public void Reset()
    {
        isActive = false;
        window = default;
        baselineWidth = 0;
        baselineHeight = 0;
        baselineDpi = DpiScale.Standard;
        isResize = false;
        cancelled = false;
        wasOverlayShowing = false;
        lastMonitor = null;
        lastLayout = null;
        lastHoveredZone = null;
    }

    private static bool IsExpectedDpiScaleChange(
        int oldW,
        int oldH,
        DpiScale oldDpi,
        int newW,
        int newH,
        DpiScale newDpi)
    {
        if (oldW <= 0 || oldH <= 0 || !oldDpi.IsValid || !newDpi.IsValid)
            return false;

        double ratioX = (double)newDpi.DpiX / oldDpi.DpiX;
        double ratioY = (double)newDpi.DpiY / oldDpi.DpiY;
        double expectedW = oldW * ratioX;
        double expectedH = oldH * ratioY;

        bool widthMatches = newW >= (expectedW * 0.75) - 16 && newW <= (expectedW * 1.30) + 16;
        bool heightMatches = newH >= (expectedH * 0.75) - 16 && newH <= (expectedH * 1.30) + 16;
        return widthMatches && heightMatches;
    }

    private static LayoutZone? HitTestZone(int cursorX, int cursorY, ComputedLayout layout)
    {
        foreach (LayoutZone zone in layout.Zones)
        {
            PhysicalRect b = zone.Bounds;
            if (cursorX >= b.Left && cursorX < b.Right && cursorY >= b.Top && cursorY < b.Bottom)
                return zone;
        }

        LayoutZone? nearest = null;
        long bestDistSq = long.MaxValue;
        int maxDist = Math.Max(GapHitMarginPx, layout.InnerGapPx + 4);

        foreach (LayoutZone zone in layout.Zones)
        {
            PhysicalRect b = zone.Bounds;
            int dx = cursorX < b.Left ? b.Left - cursorX : (cursorX >= b.Right ? cursorX - (b.Right - 1) : 0);
            int dy = cursorY < b.Top ? b.Top - cursorY : (cursorY >= b.Bottom ? cursorY - (b.Bottom - 1) : 0);
            if (dx > maxDist || dy > maxDist)
                continue;

            long distSq = (long)dx * dx + (long)dy * dy;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                nearest = zone;
            }
        }

        return nearest;
    }
}
