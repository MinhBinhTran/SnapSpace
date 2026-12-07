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
    private PhysicalRect startBounds;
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

    public void Start(WindowIdentity targetWindow, PhysicalRect startNativeBounds)
    {
        isActive = targetWindow.Handle != 0 && startNativeBounds.IsValid;
        window = targetWindow;
        startBounds = startNativeBounds;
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
        ComputedLayout? monitorLayout)
    {
        if (!isActive || cancelled)
            return new DragTickResult(false, null, null, null, true);

        if (currentNativeBounds.IsValid
            && (currentNativeBounds.Width != startBounds.Width || currentNativeBounds.Height != startBounds.Height))
        {
            isResize = true;
            wasOverlayShowing = false;
            lastHoveredZone = null;
            return new DragTickResult(false, null, null, null, false);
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
        startBounds = default;
        isResize = false;
        cancelled = false;
        wasOverlayShowing = false;
        lastMonitor = null;
        lastLayout = null;
        lastHoveredZone = null;
    }

    private static LayoutZone? HitTestZone(int cursorX, int cursorY, ComputedLayout layout)
    {
        foreach (LayoutZone zone in layout.Zones)
        {
            PhysicalRect b = zone.Bounds;
            if (cursorX >= b.Left && cursorX < b.Right && cursorY >= b.Top && cursorY < b.Bottom)
                return zone;
        }

        // Allow dropping when the cursor sits inside the inner gap close to a zone edge.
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
