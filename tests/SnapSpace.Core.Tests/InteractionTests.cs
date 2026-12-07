using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using Xunit;

namespace SnapSpace.Core.Tests;

public class InteractionTests
{
    [Fact]
    public void HotkeyValidationRejectsReservedWindowsShortcutsAndFormatsDefaults()
    {
        Assert.Equal("Ctrl+Alt+Space", HotkeyDefaults.QuickLayout.FormatDisplay());
        Assert.Equal("Ctrl+Alt+Z", HotkeyDefaults.Undo.FormatDisplay());
        Assert.Equal("Ctrl+Alt+Left", HotkeyDefaults.SnapForegroundLeft.FormatDisplay());
        Assert.Equal("Ctrl+Alt+Right", HotkeyDefaults.SnapForegroundRight.FormatDisplay());

        Assert.True(HotkeyDefaults.QuickLayout.Validate().IsValid);
        Assert.False(new HotkeyGesture(HotkeyModifiers.None, 0x20).Validate().IsValid);
        Assert.False(new HotkeyGesture(HotkeyModifiers.Win, 0x25).Validate().IsValid);
        Assert.False(new HotkeyGesture(HotkeyModifiers.Win, 0x5A).Validate().IsValid);
        Assert.False(new HotkeyGesture(HotkeyModifiers.Alt, 0x73).Validate().IsValid);
    }

    [Fact]
    public void DragStateMachineHandlesShiftDropCancelResizeAndDestroy()
    {
        var monitor = new MonitorInfo(
            @"\\.\DISPLAY1",
            @"\\.\DISPLAY1",
            true,
            new PhysicalRect(0, 0, 2560, 1440),
            new PhysicalRect(0, 0, 2560, 1400),
            DpiScale.Standard);
        ComputedLayout layout = LayoutEngine.Compute(
            BuiltInLayouts.Split67,
            GapSettings.Default,
            monitor.WorkArea,
            monitor.Dpi).Layout!;

        var window = new WindowIdentity(401, 2001, 1, 100);
        var startBounds = new PhysicalRect(100, 100, 900, 700);
        var sm = new DragSessionStateMachine();

        // 1. Valid Shift-drag into Zone 2 (right pane).
        sm.Start(window, startBounds);
        DragTickResult t1 = sm.Tick(2000, 400, new PhysicalRect(120, 120, 920, 720), isShiftDown: true, isEscDown: false, monitor, layout);
        Assert.True(t1.ShowOverlay);
        Assert.Equal(1, t1.HoveredZoneIndex);
        DragEndResult endValid = sm.End(isShiftDownAtEnd: true);
        Assert.True(endValid.ShouldPlace);
        Assert.Equal(1, endValid.TargetZone!.Index);

        // 2. Normal drag without Shift preserves Windows Snap (never shows overlay, never places).
        sm.Start(window, startBounds);
        DragTickResult tNormal = sm.Tick(2000, 400, new PhysicalRect(120, 120, 920, 720), isShiftDown: false, isEscDown: false, monitor, layout);
        Assert.False(tNormal.ShowOverlay);
        Assert.False(sm.End(isShiftDownAtEnd: false).ShouldPlace);

        // 3. Resize never triggers overlay even if Shift is held.
        sm.Start(window, startBounds);
        DragTickResult tResize = sm.Tick(950, 700, new PhysicalRect(100, 100, 950, 700), isShiftDown: true, isEscDown: false, monitor, layout);
        Assert.False(tResize.ShowOverlay);
        Assert.True(sm.IsResize);
        Assert.False(sm.End(isShiftDownAtEnd: true).ShouldPlace);

        // 4. Esc cancels permanently for this drag.
        sm.Start(window, startBounds);
        _ = sm.Tick(200, 400, new PhysicalRect(120, 120, 920, 720), isShiftDown: true, isEscDown: false, monitor, layout);
        DragTickResult tEsc = sm.Tick(200, 400, new PhysicalRect(120, 120, 920, 720), isShiftDown: true, isEscDown: true, monitor, layout);
        Assert.True(tEsc.Cancelled);
        Assert.False(tEsc.ShowOverlay);
        Assert.False(sm.End(isShiftDownAtEnd: true).ShouldPlace);

        // 5. Window destroyed mid-drag cancels cleanly.
        sm.Start(window, startBounds);
        sm.OnWindowDestroyed(window.Handle);
        Assert.True(sm.IsCancelled);
        Assert.False(sm.End(isShiftDownAtEnd: true).ShouldPlace);

        // 6. Cross-monitor DPI resize (96 -> 144 DPI = 1.5x) is NOT misclassified as manual resize.
        var mon144 = new MonitorInfo(
            @"\\.\DISPLAY2",
            @"\\.\DISPLAY2",
            false,
            new PhysicalRect(2560, 0, 5120, 1440),
            new PhysicalRect(2560, 0, 5120, 1400),
            new DpiScale(144, 144));
        ComputedLayout layout144 = LayoutEngine.Compute(
            BuiltInLayouts.Split67,
            GapSettings.Default,
            mon144.WorkArea,
            mon144.Dpi).Layout!;

        sm.Start(window, startBounds, DpiScale.Standard);
        var scaledBounds = new PhysicalRect(2600, 100, 3800, 1000); // 800x600 -> 1200x900 (1.5x)
        DragTickResult crossDpiTick = sm.Tick(4800, 400, scaledBounds, isShiftDown: true, isEscDown: false, mon144, layout144, mon144.Dpi);
        Assert.True(crossDpiTick.ShowOverlay);
        Assert.False(sm.IsResize);

        // EndWithFinalSample uses fresh drop coordinates (zone 0 at x=2700 instead of previous zone 1 at x=4800).
        DragEndResult dropResult = sm.EndWithFinalSample(2700, 400, scaledBounds, isShiftDownAtEnd: true, isEscDownAtEnd: false, mon144, layout144, mon144.Dpi);
        Assert.True(dropResult.ShouldPlace);
        Assert.Equal(0, dropResult.TargetZone!.Index);
    }
}
