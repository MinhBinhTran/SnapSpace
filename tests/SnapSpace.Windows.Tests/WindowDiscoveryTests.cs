using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class WindowDiscoveryTests
{
    [Fact]
    public void FiltersWindowsWithExactSkipReasonsAndPreservesUntitledEligibleWindows()
    {
        var platform = new FakeWindowPlatform(currentProcessId: 1000);
        var discovery = new WindowDiscoveryService(platform);

        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(1, 2000, 1, 100),
            Title = string.Empty,
            ZOrder = 0
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(2, 1000, 1, 100),
            Title = "SnapSpace",
            ZOrder = 1
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(3, 2001, 1, 100),
            IsShellOrDesktop = true,
            ClassName = "Shell_TrayWnd",
            ZOrder = 2
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(4, 2002, 1, 100),
            IsVisible = false,
            ZOrder = 3
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(5, 2003, 1, 100),
            IsCloaked = true,
            ZOrder = 4
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(6, 2004, 1, 100),
            ExStyle = NativeConstants.WsExToolWindow,
            ZOrder = 5
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(7, 2005, 1, 100),
            OwnerHandle = 1,
            ZOrder = 6
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(8, 2006, 1, 100),
            IsElevatedOrInaccessible = true,
            ZOrder = 7
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(9, 2007, 1, 100),
            IsIconic = true,
            ZOrder = 8
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(10, 2008, 1, 100),
            IsZoomed = true,
            ZOrder = 9
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(11, 2009, 1, 100),
            Style = 0,
            NativeBounds = new PhysicalRect(0, 0, 2560, 1440),
            Offsets = FrameOffsets.Zero,
            ZOrder = 10
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(12, 2010, 1, 100),
            Style = NativeConstants.WsCaption,
            ZOrder = 11
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = new WindowIdentity(13, 2011, 1, 100),
            IsValidHandle = false,
            ZOrder = 12
        });

        IReadOnlyList<WindowCandidate> all = discovery.DiscoverWindows();

        Assert.Equal(13, all.Count);
        Assert.True(all[0].IsEligible);
        Assert.Equal(WindowSkipReason.None, all[0].SkipReason);

        Assert.Equal(WindowSkipReason.OwnProcess, all[1].SkipReason);
        Assert.Equal(WindowSkipReason.ShellOrDesktop, all[2].SkipReason);
        Assert.Equal(WindowSkipReason.Invisible, all[3].SkipReason);
        Assert.Equal(WindowSkipReason.Cloaked, all[4].SkipReason);
        Assert.Equal(WindowSkipReason.ToolWindow, all[5].SkipReason);
        Assert.Equal(WindowSkipReason.OwnedWindow, all[6].SkipReason);
        Assert.Equal(WindowSkipReason.AccessDenied, all[7].SkipReason);
        Assert.Equal(WindowSkipReason.Minimized, all[8].SkipReason);
        Assert.Equal(WindowSkipReason.MaximizedUnsupported, all[9].SkipReason);
        Assert.Equal(WindowSkipReason.Fullscreen, all[10].SkipReason);
        Assert.Equal(WindowVisualState.Fullscreen, all[10].VisualState);
        Assert.Equal(WindowSkipReason.NonResizable, all[11].SkipReason);
        Assert.Equal(WindowSkipReason.InvalidHandle, all[12].SkipReason);

        IReadOnlyList<WindowCandidate> withMaximized = discovery.DiscoverWindows(
            new WindowDiscoveryOptions(IncludeMaximized: true));
        Assert.True(withMaximized[9].IsEligible);
    }
}
