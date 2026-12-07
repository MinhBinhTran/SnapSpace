using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Engine;

public sealed record WindowDiscoveryOptions(
    bool IncludeMaximized = false,
    bool IncludeNonResizable = false);

public sealed class WindowDiscoveryService
{
    private readonly IWindowPlatform platform;

    public WindowDiscoveryService(IWindowPlatform platform)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
    }

    public IReadOnlyList<WindowCandidate> DiscoverWindows(WindowDiscoveryOptions? options = null)
    {
        options ??= new WindowDiscoveryOptions();
        IReadOnlyList<RawWindowRecord> rawWindows = platform.EnumerateTopLevelWindows();
        var candidates = new List<WindowCandidate>(rawWindows.Count);

        foreach (RawWindowRecord record in rawWindows)
            candidates.Add(Evaluate(record, options));

        return candidates;
    }

    public IReadOnlyList<WindowCandidate> GetEligibleWindows(WindowDiscoveryOptions? options = null) =>
        DiscoverWindows(options).Where(candidate => candidate.IsEligible).ToArray();

    public WindowCandidate Evaluate(RawWindowRecord record, WindowDiscoveryOptions? options = null)
    {
        options ??= new WindowDiscoveryOptions();

        bool isResizable = (record.Style & NativeConstants.WsThickFrame) != 0;
        WindowVisualState visualState = ClassifyVisualState(record);
        WindowSkipReason skipReason = DetermineSkipReason(record, visualState, isResizable, options);
        PhysicalRect visibleBounds = record.VisibleBounds ?? record.NativeBounds;

        return new WindowCandidate(
            record.Identity,
            record.Title,
            record.ClassName,
            record.MonitorId,
            record.NativeBounds,
            visibleBounds,
            visualState,
            isResizable,
            record.IsElevatedOrInaccessible,
            record.ZOrder,
            skipReason == WindowSkipReason.None,
            skipReason);
    }

    private WindowVisualState ClassifyVisualState(RawWindowRecord record)
    {
        if (!record.IsValidHandle)
            return WindowVisualState.Unknown;

        if (record.IsIconic)
            return WindowVisualState.Minimized;

        if (IsFullscreen(record))
            return WindowVisualState.Fullscreen;

        if (record.IsZoomed)
            return WindowVisualState.Maximized;

        return WindowVisualState.Normal;
    }

    private WindowSkipReason DetermineSkipReason(
        RawWindowRecord record,
        WindowVisualState visualState,
        bool isResizable,
        WindowDiscoveryOptions options)
    {
        if (!record.IsValidHandle || record.Identity.Handle == 0)
            return WindowSkipReason.InvalidHandle;

        if (record.Identity.ProcessId == platform.CurrentProcessId)
            return WindowSkipReason.OwnProcess;

        if (record.IsShellOrDesktop)
            return WindowSkipReason.ShellOrDesktop;

        if (!record.IsVisible)
            return WindowSkipReason.Invisible;

        if (record.IsCloaked)
            return WindowSkipReason.Cloaked;

        bool isToolWindow = (record.ExStyle & NativeConstants.WsExToolWindow) != 0;
        bool isAppWindow = (record.ExStyle & NativeConstants.WsExAppWindow) != 0;
        if (isToolWindow && !isAppWindow)
            return WindowSkipReason.ToolWindow;

        if (record.OwnerHandle != 0 && !isAppWindow)
            return WindowSkipReason.OwnedWindow;

        if (record.IsElevatedOrInaccessible)
            return WindowSkipReason.AccessDenied;

        if (visualState == WindowVisualState.Minimized)
            return WindowSkipReason.Minimized;

        if (visualState == WindowVisualState.Fullscreen)
            return WindowSkipReason.Fullscreen;

        if (visualState == WindowVisualState.Maximized && !options.IncludeMaximized)
            return WindowSkipReason.MaximizedUnsupported;

        if (!isResizable && !options.IncludeNonResizable)
            return WindowSkipReason.NonResizable;

        if (!record.NativeBounds.IsValid)
            return WindowSkipReason.ZeroOrInvalidBounds;

        return WindowSkipReason.None;
    }

    private static bool IsFullscreen(RawWindowRecord record)
    {
        if (record.MonitorBounds is not PhysicalRect monitor || !monitor.IsValid)
            return false;

        PhysicalRect bounds = record.VisibleBounds ?? record.NativeBounds;
        if (!bounds.IsValid)
            return false;

        bool coversMonitor =
            bounds.Left <= monitor.Left
            && bounds.Top <= monitor.Top
            && bounds.Right >= monitor.Right
            && bounds.Bottom >= monitor.Bottom;

        if (!coversMonitor)
            return false;

        bool hasCaption = (record.Style & NativeConstants.WsCaption) == NativeConstants.WsCaption;
        return !hasCaption;
    }
}
