using SnapSpace.App.ViewModels;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class MainViewModelTests
{
    [Fact]
    public void ChangingLayoutAndGapsUpdatesPreviewWithoutMovingWindows()
    {
        var platform = new FakeWindowPlatform();
        var state = new FakeWindowState
        {
            Identity = new WindowIdentity(501, 2001, 1, 100),
            Title = "Browser"
        };
        platform.AddOrUpdateWindow(state);

        var vm = new MainViewModel(platform);
        Assert.NotNull(vm.CurrentPreviewLayout);
        Assert.Equal(9, vm.Layouts.Count);

        vm.SelectedLayout = vm.Layouts.First(l => l.Id == "grid-2x2");
        vm.OuterGapDip = 20;
        vm.InnerGapDip = 16;

        Assert.Equal(4, vm.CurrentPreviewLayout!.Zones.Count);
        Assert.Equal(20, vm.CurrentPreviewLayout.OuterGapPx);
        Assert.Equal(16, vm.CurrentPreviewLayout.InnerGapPx);
        Assert.Equal(0, state.SetWindowPosCalls);
    }

    [Fact]
    public async Task PreventsDuplicateWindowSelectionAndHandlesStaleWindowOnApply()
    {
        var platform = new FakeWindowPlatform();
        var id1 = new WindowIdentity(502, 2002, 1, 100);
        var id2 = new WindowIdentity(503, 2003, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, Title = "Editor", ZOrder = 0 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, Title = "Terminal", ZOrder = 1 });

        var vm = new MainViewModel(platform);
        vm.AutoAssignWindows();
        Assert.True(vm.CanApply);
        Assert.False(vm.CanUndo);

        // Selecting id1 in Zone 2 must clear id1 from Zone 1 (no duplicate window).
        WindowOptionItem option1 = vm.WindowOptions.First(w => w.Identity?.Handle == id1.Handle);
        vm.ZoneAssignments[1].SelectedWindow = option1;
        Assert.Equal(WindowOptionItem.Empty, vm.ZoneAssignments[0].SelectedWindow);

        // Re-assign both and apply cleanly.
        vm.AutoAssignWindows();
        await vm.ApplyAsync();
        Assert.True(vm.CanUndo);
        Assert.Equal(StatusSeverity.Success, vm.StatusSeverity);

        // Close id2 before Undo -> partial Undo feedback without crash.
        platform.RemoveWindow(id2.Handle);
        await vm.UndoAsync();
        Assert.Equal(StatusSeverity.Warning, vm.StatusSeverity);

        // Re-add id2, re-assign, then remove id2 between selection and Apply -> partial Apply feedback.
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, Title = "Terminal", ZOrder = 1 });
        vm.RefreshWindows();
        vm.AutoAssignWindows();
        platform.RemoveWindow(id2.Handle);
        await vm.ApplyAsync();
        Assert.Equal(StatusSeverity.Warning, vm.StatusSeverity);
    }

    [Fact]
    public void EmptyWindowListAndInvalidGeometryDisableApply()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors(new MonitorInfo(
            @"\\.\DISPLAY1",
            @"\\.\DISPLAY1",
            true,
            new PhysicalRect(0, 0, 120, 120),
            new PhysicalRect(0, 0, 120, 120),
            DpiScale.Standard));

        var vm = new MainViewModel(platform);
        Assert.False(vm.HasEligibleWindows);
        Assert.False(vm.CanApply);

        vm.OuterGapDip = 60;
        Assert.True(vm.HasLayoutValidationError);
        Assert.Null(vm.CurrentPreviewLayout);
        Assert.False(vm.CanApply);
    }
}
