using System.Text.Json;
using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using Xunit;

namespace SnapSpace.Core.Tests;

public class DisplayProfileTests
{
    private static MonitorInfo MakeMonitor(
        string gdiId,
        string stableId,
        bool isPrimary,
        int left,
        int top,
        int width,
        int height,
        int dpi = 120,
        double hz = 120.0,
        DisplayConnectorKind connector = DisplayConnectorKind.Internal,
        DisplayOrientation orientation = DisplayOrientation.Landscape,
        bool isDuplicated = false,
        IReadOnlyList<string>? dupTargets = null) =>
        new(
            gdiId,
            gdiId,
            isPrimary,
            new PhysicalRect(left, top, left + width, top + height),
            new PhysicalRect(left, top, left + width, top + height - 48),
            new DpiScale(dpi, dpi),
            hz,
            stableId,
            stableId,
            connector,
            orientation,
            isDuplicated,
            dupTargets);

    [Fact]
    public void TopologyDetectorDistinguishesLaptopExternalExtendedDuplicatedMultiAndUnknown()
    {
        var internalMon = MakeMonitor(@"\\.\DISPLAY1", "DISPLAY#INT#01", true, 0, 0, 1920, 1200, 120, 120.0, DisplayConnectorKind.Internal);
        var externalMon = MakeMonitor(@"\\.\DISPLAY2", "DISPLAY#EXT#02", false, 1920, 0, 2560, 1440, 96, 60.0, DisplayConnectorKind.External);
        var thirdMon = MakeMonitor(@"\\.\DISPLAY3", "DISPLAY#EXT#03", false, -1440, 0, 1440, 2560, 96, 144.0, DisplayConnectorKind.External, DisplayOrientation.Portrait);

        DisplayTopologySnapshot laptop = DisplayTopologyDetector.Detect([internalMon]);
        Assert.Equal(DisplayTopologyKind.LaptopOnly, laptop.Kind);
        Assert.False(laptop.HasMixedDpi);
        Assert.False(laptop.HasMixedRefreshRate);

        DisplayTopologySnapshot extOnly = DisplayTopologyDetector.Detect([externalMon with { IsPrimary = true }]);
        Assert.Equal(DisplayTopologyKind.ExternalOnly, extOnly.Kind);

        DisplayTopologySnapshot extended = DisplayTopologyDetector.Detect([internalMon, externalMon]);
        Assert.Equal(DisplayTopologyKind.Extended, extended.Kind);
        Assert.True(extended.HasMixedDpi);
        Assert.True(extended.HasMixedRefreshRate);
        Assert.Equal(new PhysicalRect(0, 0, 4480, 1440), extended.VirtualDesktopBounds);

        var dupMon = MakeMonitor(@"\\.\DISPLAY1", "DISPLAY#INT#01", true, 0, 0, 1920, 1080, 96, 60.0, DisplayConnectorKind.Internal,
            isDuplicated: true, dupTargets: ["DISPLAY#INT#01", "DISPLAY#EXT#02"]);
        DisplayTopologySnapshot dup = DisplayTopologyDetector.Detect([dupMon]);
        Assert.Equal(DisplayTopologyKind.Duplicated, dup.Kind);

        DisplayTopologySnapshot multi = DisplayTopologyDetector.Detect([internalMon, externalMon, thirdMon]);
        Assert.Equal(DisplayTopologyKind.MultiMonitor, multi.Kind);
        Assert.Equal(new PhysicalRect(-1440, 0, 4480, 2560), multi.VirtualDesktopBounds);

        var unknownMon = MakeMonitor(@"\\.\DISPLAY9", "DISPLAY#UNK#09", true, 0, 0, 1920, 1080, 96, 60.0, DisplayConnectorKind.Unknown);
        Assert.Equal(DisplayTopologyKind.Unknown, DisplayTopologyDetector.Detect([unknownMon]).Kind);
        Assert.Equal(DisplayTopologyKind.Unknown, DisplayTopologyDetector.Detect(Array.Empty<MonitorInfo>()).Kind);
    }

    [Fact]
    public void ProfileManagerMatchesAcrossReconnectWithChangedGdiDeviceNameAndIsolatesPreferences()
    {
        var manager = new DisplayProfileManager();
        var defaults = AppSettings.CreateDefault();

        var intMon1 = MakeMonitor(@"\\.\DISPLAY1", "DISPLAY#AUO#01", true, 0, 0, 1920, 1200, 120, 120.0, DisplayConnectorKind.Internal);
        var extMon1 = MakeMonitor(@"\\.\DISPLAY2", "DISPLAY#DELL#02", false, 1920, 0, 2560, 1440, 96, 60.0, DisplayConnectorKind.External);

        // Laptop only -> customize layout & gaps
        ProfileResolutionResult rLaptop = manager.ResolveForTopology(
            DisplayTopologyDetector.Detect([intMon1]), defaults, BuiltInLayouts.All);
        Assert.True(rLaptop.CreatedNewProfile);
        manager.UpdateMonitorPreference(rLaptop.Profile, intMon1, BuiltInLayouts.Split50.Id, 8, 6, false, 120);

        // Extended -> customize each monitor independently
        ProfileResolutionResult rExt = manager.ResolveForTopology(
            DisplayTopologyDetector.Detect([intMon1, extMon1]), defaults, BuiltInLayouts.All);
        Assert.True(rExt.ProfileChanged);
        Assert.True(rExt.CreatedNewProfile);
        manager.UpdateMonitorPreference(rExt.Profile, intMon1, BuiltInLayouts.ThreeColumns.Id, 20, 16, true, 150);
        manager.UpdateMonitorPreference(rExt.Profile, extMon1, BuiltInLayouts.Grid2x2.Id, 12, 10, true, 160);

        // Reconnect external monitor with swapped GDI name \\.\DISPLAY5 -> still matches same Extended profile!
        var extMonReconnected = MakeMonitor(@"\\.\DISPLAY5", "DISPLAY#DELL#02", false, 1920, 0, 2560, 1440, 96, 60.0, DisplayConnectorKind.External);
        ProfileResolutionResult rExtReconnect = manager.ResolveForTopology(
            DisplayTopologyDetector.Detect([intMon1, extMonReconnected]), defaults, BuiltInLayouts.All);
        Assert.False(rExtReconnect.CreatedNewProfile);
        Assert.Equal(rExt.Profile.Id, rExtReconnect.Profile.Id);

        MonitorProfilePreference extPref = manager.GetMonitorPreference(rExtReconnect.Profile, extMonReconnected, BuiltInLayouts.All);
        Assert.Equal(BuiltInLayouts.Grid2x2.Id, extPref.LayoutId);
        Assert.Equal(12, extPref.OuterGapDip);

        // Switch back to Laptop Only -> Laptop Only preference remains isolated from Extended!
        ProfileResolutionResult rLaptopBack = manager.ResolveForTopology(
            DisplayTopologyDetector.Detect([intMon1]), defaults, BuiltInLayouts.All);
        Assert.Equal(rLaptop.Profile.Id, rLaptopBack.Profile.Id);
        MonitorProfilePreference laptopPref = manager.GetMonitorPreference(rLaptopBack.Profile, intMon1, BuiltInLayouts.All);
        Assert.Equal(BuiltInLayouts.Split50.Id, laptopPref.LayoutId);
        Assert.Equal(8, laptopPref.OuterGapDip);
        Assert.False(laptopPref.EnableAnimations);
    }

    [Fact]
    public void ManualOverridePreventsAutoSwitchUntilReEnabled()
    {
        var manager = new DisplayProfileManager();
        var defaults = AppSettings.CreateDefault();
        var intMon = MakeMonitor(@"\\.\DISPLAY1", "DISPLAY#INT#01", true, 0, 0, 1920, 1200, 120, 120.0, DisplayConnectorKind.Internal);
        var extMon = MakeMonitor(@"\\.\DISPLAY2", "DISPLAY#EXT#02", true, 0, 0, 2560, 1440, 96, 60.0, DisplayConnectorKind.External);

        ProfileResolutionResult p1 = manager.ResolveForTopology(DisplayTopologyDetector.Detect([intMon]), defaults, BuiltInLayouts.All);
        ProfileResolutionResult p2 = manager.ResolveForTopology(DisplayTopologyDetector.Detect([extMon]), defaults, BuiltInLayouts.All);

        manager.AutoSwitchEnabled = false;
        manager.SelectManualProfile(p1.Profile.Id);

        ProfileResolutionResult stayedManual = manager.ResolveForTopology(DisplayTopologyDetector.Detect([extMon]), defaults, BuiltInLayouts.All);
        Assert.Equal(p1.Profile.Id, stayedManual.Profile.Id);
        Assert.Equal("ManualOverride", stayedManual.MatchReason);

        manager.AutoSwitchEnabled = true;
        ProfileResolutionResult resumedAuto = manager.ResolveForTopology(DisplayTopologyDetector.Detect([extMon]), defaults, BuiltInLayouts.All);
        Assert.Equal(p2.Profile.Id, resumedAuto.Profile.Id);
    }

    [Fact]
    public void AdaptiveAnimationPolicyRespectsPerMonitorRefreshRateAndReducedMotion()
    {
        var mon120 = MakeMonitor(@"\\.\DISPLAY1", "INT", true, 0, 0, 1920, 1200, 120, 120.0, DisplayConnectorKind.Internal);
        var mon60 = MakeMonitor(@"\\.\DISPLAY2", "EXT", false, 1920, 0, 2560, 1440, 96, 60.0, DisplayConnectorKind.External);
        var monInvalid = MakeMonitor(@"\\.\DISPLAY3", "UNK", false, 0, 0, 1920, 1080, 96, -5.0, DisplayConnectorKind.External);

        MonitorAnimationPolicy pol120 = AdaptiveAnimationPolicy.Resolve(mon120, null, true, true);
        MonitorAnimationPolicy pol60 = AdaptiveAnimationPolicy.Resolve(mon60, null, true, true);
        MonitorAnimationPolicy polInvalid = AdaptiveAnimationPolicy.Resolve(monInvalid, null, true, true);
        MonitorAnimationPolicy polReduced = AdaptiveAnimationPolicy.Resolve(mon120, null, true, false);

        Assert.True(pol120.ShouldAnimate);
        Assert.Equal(120.0, pol120.TargetRefreshRateHz);
        Assert.InRange(pol120.TargetFrameIntervalMs, 8.30, 8.36);

        Assert.True(pol60.ShouldAnimate);
        Assert.Equal(60.0, pol60.TargetRefreshRateHz);
        Assert.InRange(pol60.TargetFrameIntervalMs, 16.60, 16.70);

        Assert.Equal(60.0, polInvalid.TargetRefreshRateHz);
        Assert.False(polReduced.ShouldAnimate);
    }

    [Fact]
    public void SettingsV1MigratesToV2NonDestructivelyWithoutPersistingHwnds()
    {
        var v1 = new AppSettings
        {
            SchemaVersion = 1,
            ThemeMode = "Light",
            OuterGapDip = 18,
            InnerGapDip = 10,
            SelectedLayoutId = BuiltInLayouts.ThreeColumns.Id
        };
        v1.PreferredLayoutByMonitor[@"\\.\DISPLAY1"] = BuiltInLayouts.Grid2x2.Id;

        v1.ValidateAndNormalize();
        Assert.Equal(AppSettings.CurrentSchemaVersion, v1.SchemaVersion);
        Assert.Equal("Light", v1.ThemeMode);
        Assert.Equal(18, v1.OuterGapDip);
        Assert.Equal(BuiltInLayouts.Grid2x2.Id, v1.PreferredLayoutByMonitor[@"\\.\DISPLAY1"]);

        string json = JsonSerializer.Serialize(v1);
        Assert.DoesNotContain("hwnd", json, StringComparison.OrdinalIgnoreCase);
    }
}
