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

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string ThemeMode { get; set; } = "Dark";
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
    public Dictionary<string, HotkeyGestureDto> Hotkeys { get; set; } = CreateDefaultHotkeys();
    public Dictionary<string, string> PreferredLayoutByMonitor { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<CustomLayoutDto> CustomLayouts { get; set; } = new();

    public static AppSettings CreateDefault() => new();

    public void ValidateAndNormalize()
    {
        if (SchemaVersion <= 0)
            SchemaVersion = CurrentSchemaVersion;

        if (!string.Equals(ThemeMode, "Dark", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ThemeMode, "Light", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ThemeMode, "System", StringComparison.OrdinalIgnoreCase))
        {
            ThemeMode = "Dark";
        }

        OuterGapDip = Math.Clamp(OuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
        InnerGapDip = Math.Clamp(InnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
        AnimationDurationMs = Math.Clamp(AnimationDurationMs, 120, 180);

        if (string.IsNullOrWhiteSpace(SelectedLayoutId))
            SelectedLayoutId = BuiltInLayouts.Default.Id;

        Hotkeys ??= CreateDefaultHotkeys();
        PreferredLayoutByMonitor ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        CustomLayouts ??= new List<CustomLayoutDto>();
    }

    public static Dictionary<string, HotkeyGestureDto> CreateDefaultHotkeys() =>
        HotkeyDefaults.All.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => HotkeyGestureDto.FromGesture(kvp.Value),
            StringComparer.OrdinalIgnoreCase);
}
