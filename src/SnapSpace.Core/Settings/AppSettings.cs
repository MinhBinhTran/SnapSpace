using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;

namespace SnapSpace.Core.Settings;

public sealed class HotkeyGestureDto
{
    public uint Modifiers { get; set; }
    public uint VirtualKey { get; set; }

    public HotkeyGesture ToGesture() => new((HotkeyModifiers)Modifiers, VirtualKey);

    public static HotkeyGestureDto FromGesture(HotkeyGesture gesture) =>
        new()
        {
            Modifiers = (uint)gesture.BaseModifiers,
            VirtualKey = gesture.VirtualKey
        };
}

public sealed class LayoutBranchDto
{
    public int Weight { get; set; } = 50;
    public LayoutNodeDto Child { get; set; } = new();
}

public sealed class LayoutNodeDto
{
    public string Kind { get; set; } = "Leaf";
    public string? Label { get; set; }
    public string Orientation { get; set; } = "Columns";
    public List<LayoutBranchDto> Branches { get; set; } = new();
    public int WidthPercent { get; set; } = 70;
    public int HeightPercent { get; set; } = 90;
    public LayoutNodeDto? Child { get; set; }
}

public sealed class CustomLayoutDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public LayoutNodeDto Root { get; set; } = new();
}

public sealed class MonitorProfilePreferenceDto
{
    public string MonitorStableId { get; set; } = string.Empty;
    public string MonitorFriendlyName { get; set; } = string.Empty;
    public string LayoutId { get; set; } = BuiltInLayouts.Default.Id;
    public int OuterGapDip { get; set; } = LayoutDefaults.OuterGapDip;
    public int InnerGapDip { get; set; } = LayoutDefaults.InnerGapDip;
    public bool EnableAnimations { get; set; } = true;
    public int AnimationDurationMs { get; set; } = 150;
}

public sealed class DisplayProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TopologyKind { get; set; } = "Unknown";
    public string TopologySignature { get; set; } = string.Empty;
    public List<string> MonitorStableIds { get; set; } = new();
    public bool IsAutoCreated { get; set; } = true;
    public Dictionary<string, MonitorProfilePreferenceDto> MonitorPreferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string DefaultLayoutId { get; set; } = BuiltInLayouts.Default.Id;
    public int DefaultOuterGapDip { get; set; } = LayoutDefaults.OuterGapDip;
    public int DefaultInnerGapDip { get; set; } = LayoutDefaults.InnerGapDip;
    public bool DefaultEnableAnimations { get; set; } = true;
    public int DefaultAnimationDurationMs { get; set; } = 150;
    public DateTimeOffset LastUsedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string ThemeMode { get; set; } = "Dark";
    public string ColorPalette { get; set; } = "BlueSteel";
    public int OuterGapDip { get; set; } = LayoutDefaults.OuterGapDip;
    public int InnerGapDip { get; set; } = LayoutDefaults.InnerGapDip;
    public string SelectedLayoutId { get; set; } = BuiltInLayouts.Default.Id;
    public bool AllowRestoreMaximized { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool HasShownCloseToTrayNotice { get; set; }
    public bool HasCompletedStartupConsent { get; set; }
    public bool StartMinimizedToTray { get; set; } = true;
    public bool EnableAnimations { get; set; } = true;
    public int AnimationDurationMs { get; set; } = 150;
    public bool EnableGlobalHotkeys { get; set; } = true;
    public bool EnableShiftDragOverlay { get; set; } = true;
    public bool AutoSwitchDisplayProfiles { get; set; } = true;
    public bool NotifyOnDisplayProfileChange { get; set; }
    public string? ManualDisplayProfileId { get; set; }
    public string? LastActiveDisplayProfileId { get; set; }
    public Dictionary<string, HotkeyGestureDto> Hotkeys { get; set; } = CreateDefaultHotkeys();
    public Dictionary<string, string> PreferredLayoutByMonitor { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<CustomLayoutDto> CustomLayouts { get; set; } = new();
    public List<DisplayProfileDto> DisplayProfiles { get; set; } = new();

    public static AppSettings CreateDefault() => new();

    public void ValidateAndNormalize()
    {
        // Migrate v1 settings safely to v2 while preserving all existing user values.
        if (SchemaVersion <= 1)
            SchemaVersion = CurrentSchemaVersion;

        if (!string.Equals(ThemeMode, "Dark", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ThemeMode, "Light", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ThemeMode, "System", StringComparison.OrdinalIgnoreCase))
        {
            ThemeMode = "Dark";
        }

        if (string.Equals(ColorPalette, "CyanGraphite", StringComparison.OrdinalIgnoreCase))
            ColorPalette = "CyanGraphite";
        else
            ColorPalette = "BlueSteel";

        OuterGapDip = Math.Clamp(OuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
        InnerGapDip = Math.Clamp(InnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
        AnimationDurationMs = Math.Clamp(AnimationDurationMs, 120, 180);

        if (string.IsNullOrWhiteSpace(SelectedLayoutId))
            SelectedLayoutId = BuiltInLayouts.Default.Id;

        Hotkeys ??= CreateDefaultHotkeys();
        PreferredLayoutByMonitor ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        CustomLayouts ??= new List<CustomLayoutDto>();
        DisplayProfiles ??= new List<DisplayProfileDto>();

        var seenProfileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedProfiles = new List<DisplayProfileDto>(DisplayProfiles.Count);
        foreach (DisplayProfileDto profile in DisplayProfiles)
        {
            if (profile is null || string.IsNullOrWhiteSpace(profile.Id) || !seenProfileIds.Add(profile.Id))
                continue;

            profile.DefaultOuterGapDip = Math.Clamp(profile.DefaultOuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
            profile.DefaultInnerGapDip = Math.Clamp(profile.DefaultInnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
            profile.DefaultAnimationDurationMs = Math.Clamp(profile.DefaultAnimationDurationMs, 120, 180);
            if (string.IsNullOrWhiteSpace(profile.DefaultLayoutId))
                profile.DefaultLayoutId = BuiltInLayouts.Default.Id;
            profile.MonitorStableIds ??= new List<string>();
            profile.MonitorPreferences ??= new Dictionary<string, MonitorProfilePreferenceDto>(StringComparer.OrdinalIgnoreCase);

            foreach (MonitorProfilePreferenceDto pref in profile.MonitorPreferences.Values)
            {
                if (string.IsNullOrWhiteSpace(pref.LayoutId))
                    pref.LayoutId = profile.DefaultLayoutId;
                pref.OuterGapDip = Math.Clamp(pref.OuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
                pref.InnerGapDip = Math.Clamp(pref.InnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
                pref.AnimationDurationMs = Math.Clamp(pref.AnimationDurationMs, 120, 180);
            }

            normalizedProfiles.Add(profile);
        }

        DisplayProfiles = normalizedProfiles;
    }

    public static Dictionary<string, HotkeyGestureDto> CreateDefaultHotkeys() =>
        HotkeyDefaults.All.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => HotkeyGestureDto.FromGesture(kvp.Value),
            StringComparer.OrdinalIgnoreCase);
}
