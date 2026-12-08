using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using SnapSpace.App.Runtime;
using SnapSpace.App.Themes;
using SnapSpace.App.Windows;
using SnapSpace.Core;
using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Integration;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;

namespace SnapSpace.App.ViewModels;

internal enum AppTab
{
    Layouts,
    Presets,
    Displays,
    Settings
}

internal enum StatusSeverity
{
    Info,
    Success,
    Warning,
    Error
}

internal sealed record MonitorOptionItem(MonitorInfo Monitor, string DisplayName)
{
    public static MonitorOptionItem FromMonitor(MonitorInfo monitor)
    {
        int scalePercent = (int)Math.Round(monitor.Dpi.DpiX * 100.0 / SnapSpace.Core.Geometry.DpiScale.StandardDpi);
        string primaryTag = monitor.IsPrimary ? " (Chính)" : string.Empty;
        string connTag = monitor.ConnectorKind switch
        {
            DisplayConnectorKind.Internal => "Laptop",
            DisplayConnectorKind.External => "Ngoài",
            _ => string.Empty
        };
        string oriTag = monitor.Orientation is DisplayOrientation.Portrait or DisplayOrientation.PortraitFlipped
            ? " · Dọc"
            : string.Empty;
        string namePart = !string.IsNullOrWhiteSpace(monitor.FriendlyName) && !string.Equals(monitor.FriendlyName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase)
            ? $"{monitor.FriendlyName} [{monitor.DeviceName}]"
            : monitor.DeviceName;
        string connPart = string.IsNullOrEmpty(connTag) ? string.Empty : $" · {connTag}";
        string hzPart = monitor.RefreshRateHz > 0 ? $" · {(int)Math.Round(monitor.RefreshRateHz)} Hz" : string.Empty;
        string label = $"{namePart}{primaryTag}{connPart} · {monitor.WorkArea.Width}×{monitor.WorkArea.Height}{oriTag} · {scalePercent}%{hzPart}";
        return new MonitorOptionItem(monitor, label);
    }
}

internal sealed record WorkspaceMonitorCanvasItem(
    MonitorInfo Monitor,
    string Title,
    string ResolutionText,
    string MetricsText,
    string LayoutName,
    bool IsPrimary,
    bool IsSelected,
    double Left,
    double Top,
    double Width,
    double Height,
    ComputedLayout? PreviewLayout);

internal sealed record DisplayProfileItemViewModel(string Id, string Name, DisplayTopologyKind TopologyKind)
{
    public string DisplayLabel => TopologyKind switch
    {
        DisplayTopologyKind.LaptopOnly => $"{Name} (Laptop)",
        DisplayTopologyKind.ExternalOnly => $"{Name} (Màn ngoài)",
        DisplayTopologyKind.Extended => $"{Name} (Mở rộng)",
        DisplayTopologyKind.Duplicated => $"{Name} (Nhân bản)",
        DisplayTopologyKind.MultiMonitor => $"{Name} (Đa màn)",
        _ => Name
    };
}

internal sealed record ThemeOptionItem(AppThemeMode Mode, string DisplayName);
internal sealed record PaletteOptionItem(AppColorPalette Palette, string DisplayName, string AccentHex);

internal sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly SnapSpaceRuntime runtime;
    private readonly bool ownsRuntime;
    private readonly Dispatcher? uiDispatcher;

    private AppTab activeTab = AppTab.Layouts;
    private MonitorOptionItem? selectedMonitor;
    private LayoutPresetItemViewModel? selectedLayout;
    private DisplayProfileItemViewModel? selectedDisplayProfile;
    private bool isSyncingFromRuntime;
    private int outerGapDip = LayoutDefaults.OuterGapDip;
    private int innerGapDip = LayoutDefaults.InnerGapDip;
    private ComputedLayout? currentPreviewLayout;
    private IReadOnlyDictionary<int, string>? zoneLabels;
    private string? layoutValidationError;
    private string activeTopologySummary = "Đang nhận diện cấu hình màn hình...";
    private string activeProfileModeBadge = "Tự động";
    private bool isBusy;
    private string statusMessage = "Chọn bố cục và cửa sổ để sắp xếp.";
    private StatusSeverity statusSeverity = StatusSeverity.Info;
    private bool disposed;

    public MainViewModel()
        : this(new Win32WindowPlatform(), null, null)
    {
    }

    public MainViewModel(
        IWindowPlatform platform,
        SettingsStore? settingsStore = null,
        StartupRegistrationService? startupService = null,
        IHotkeyPlatform? hotkeyPlatform = null)
        : this(new SnapSpaceRuntime(platform, settingsStore, startupService, hotkeyPlatform), ownsRuntime: true)
    {
    }

    internal MainViewModel(SnapSpaceRuntime runtime)
        : this(runtime, ownsRuntime: false)
    {
    }

    private MainViewModel(SnapSpaceRuntime runtime, bool ownsRuntime)
    {
        this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        this.ownsRuntime = ownsRuntime;
        uiDispatcher = Application.Current?.Dispatcher is { } appDisp && appDisp.CheckAccess() ? appDisp : null;

        this.runtime.StateChanged += OnRuntimeStateChanged;
        this.runtime.ThemeChanged += OnRuntimeThemeChanged;
        this.runtime.DisplayProfileNotificationRequested += OnRuntimeDisplayProfileNotification;
        this.runtime.ExitRequested += OnRuntimeExitRequested;
        this.runtime.StatusChanged += OnRuntimeStatusChanged;

        Monitors = new ObservableCollection<MonitorOptionItem>();
        WorkspaceMonitors = new ObservableCollection<WorkspaceMonitorCanvasItem>();
        DisplayProfiles = new ObservableCollection<DisplayProfileItemViewModel>();
        Layouts = new ObservableCollection<LayoutPresetItemViewModel>();
        WindowOptions = new ObservableCollection<WindowOptionItem> { WindowOptionItem.Empty };
        ZoneAssignments = new ObservableCollection<ZoneAssignmentItemViewModel>();

        ThemeOptions = new ObservableCollection<ThemeOptionItem>
        {
            new(AppThemeMode.Dark, "Tối (Mặc định)"),
            new(AppThemeMode.Light, "Sáng"),
            new(AppThemeMode.System, "Theo hệ thống")
        };

        PaletteOptions = new ObservableCollection<PaletteOptionItem>
        {
            new(AppColorPalette.BlueSteel, "Blue Steel (Mặc định)", "#3B82F6"),
            new(AppColorPalette.CyanGraphite, "Cyan Graphite", "#06B6D4")
        };

        RefreshCommand = new RelayCommand(RefreshEnvironment, () => !IsBusy);
        AutoAssignCommand = new RelayCommand(AutoAssignWindows, () => !IsBusy && HasEligibleWindows);
        ResetGapsCommand = new RelayCommand(ResetGaps, () => !IsBusy);
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, () => CanApply);
        UndoCommand = new AsyncRelayCommand(UndoAsync, () => CanUndo);
        SelectLayoutsTabCommand = new RelayCommand(() => ActiveTab = AppTab.Layouts);
        SelectPresetsTabCommand = new RelayCommand(() => ActiveTab = AppTab.Presets);
        SelectDisplaysTabCommand = new RelayCommand(() => ActiveTab = AppTab.Displays);
        SelectSettingsTabCommand = new RelayCommand(() => ActiveTab = AppTab.Settings);
        ExitApplicationCommand = new RelayCommand(() => this.runtime.RequestExit());
        CreateCustomLayoutCommand = new RelayCommand(OpenCreateCustomLayoutDialog, () => !IsBusy && SelectedMonitor is not null);
        DuplicateLayoutCommand = new RelayCommand(DuplicateSelectedLayout, () => !IsBusy && SelectedLayout is not null);
        EditCustomLayoutCommand = new RelayCommand(OpenEditCustomLayoutDialog, () => CanEditSelectedLayout);
        DeleteCustomLayoutCommand = new RelayCommand(ConfirmAndDeleteSelectedCustomLayout, () => CanDeleteSelectedLayout);
        ResetHotkeysCommand = new RelayCommand(() => this.runtime.ResetHotkeysToDefaults(), () => !IsBusy);
        AcceptStartupConsentCommand = new RelayCommand(() => this.runtime.CompleteStartupConsent(enableStartup: true));
        DeclineStartupConsentCommand = new RelayCommand(() => this.runtime.CompleteStartupConsent(enableStartup: false));

        SyncAllFromRuntime();
        RefreshWindows();
    }

    public event EventHandler<AppThemeMode>? ThemeChanged;
    public event EventHandler? ExitRequested;
    public event EventHandler<(string Title, string Message)>? DisplayProfileNotificationRequested;

    public ObservableCollection<MonitorOptionItem> Monitors { get; }
    public ObservableCollection<WorkspaceMonitorCanvasItem> WorkspaceMonitors { get; }
    public ObservableCollection<DisplayProfileItemViewModel> DisplayProfiles { get; }
    public ObservableCollection<LayoutPresetItemViewModel> Layouts { get; }
    public ObservableCollection<WindowOptionItem> WindowOptions { get; }
    public ObservableCollection<ZoneAssignmentItemViewModel> ZoneAssignments { get; }
    public ObservableCollection<ThemeOptionItem> ThemeOptions { get; }
    public ObservableCollection<PaletteOptionItem> PaletteOptions { get; }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand AutoAssignCommand { get; }
    public RelayCommand ResetGapsCommand { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public AsyncRelayCommand UndoCommand { get; }
    public RelayCommand SelectLayoutsTabCommand { get; }
    public RelayCommand SelectPresetsTabCommand { get; }
    public RelayCommand SelectDisplaysTabCommand { get; }
    public RelayCommand SelectSettingsTabCommand { get; }
    public RelayCommand ExitApplicationCommand { get; }
    public RelayCommand CreateCustomLayoutCommand { get; }
    public RelayCommand DuplicateLayoutCommand { get; }
    public RelayCommand EditCustomLayoutCommand { get; }
    public RelayCommand DeleteCustomLayoutCommand { get; }
    public RelayCommand ResetHotkeysCommand { get; }
    public RelayCommand AcceptStartupConsentCommand { get; }
    public RelayCommand DeclineStartupConsentCommand { get; }

    public DisplayProfileManager DisplayProfileManager => runtime.ProfileManager;
    public bool CanEditSelectedLayout => !IsBusy && SelectedLayout is { Definition.IsBuiltIn: false };
    public bool CanDeleteSelectedLayout => CanEditSelectedLayout;
    public bool ShowStartupConsentPrompt => !StartWithWindows && !runtime.HasCompletedStartupConsent;

    public AppTab ActiveTab
    {
        get => activeTab;
        set
        {
            if (!SetProperty(ref activeTab, value))
                return;

            OnPropertyChanged(nameof(IsLayoutsTab));
            OnPropertyChanged(nameof(IsPresetsTab));
            OnPropertyChanged(nameof(IsDisplaysTab));
            OnPropertyChanged(nameof(IsSettingsTab));
        }
    }

    public bool IsLayoutsTab => ActiveTab == AppTab.Layouts;
    public bool IsPresetsTab => ActiveTab == AppTab.Presets;
    public bool IsDisplaysTab => ActiveTab == AppTab.Displays;
    public bool IsSettingsTab => ActiveTab == AppTab.Settings;

    public MonitorOptionItem? SelectedMonitor
    {
        get => selectedMonitor;
        set
        {
            if (!SetProperty(ref selectedMonitor, value))
                return;

            if (value is not null && !isSyncingFromRuntime)
                ApplyMonitorPreferenceToUi(value.Monitor);

            RecomputeAllPreviews();
            RebuildWorkspaceCanvas();
            OnPropertyChanged(nameof(OuterGapPx));
            OnPropertyChanged(nameof(InnerGapPx));
            OnPropertyChanged(nameof(SelectedMonitorTitle));
            OnPropertyChanged(nameof(SelectedMonitorSpecs));
            RaiseCommandStates();
        }
    }

    public string SelectedMonitorTitle =>
        SelectedMonitor is null
            ? "Chưa chọn màn hình"
            : (!string.IsNullOrWhiteSpace(SelectedMonitor.Monitor.FriendlyName)
                ? SelectedMonitor.Monitor.FriendlyName
                : SelectedMonitor.Monitor.DeviceName);

    public string SelectedMonitorSpecs
    {
        get
        {
            if (SelectedMonitor is null)
                return "—";
            MonitorInfo m = SelectedMonitor.Monitor;
            int dpiPct = (int)Math.Round(m.Dpi.DpiX * 100.0 / SnapSpace.Core.Geometry.DpiScale.StandardDpi);
            string hz = m.RefreshRateHz > 0 ? $"{(int)Math.Round(m.RefreshRateHz)} Hz" : "Chưa rõ Hz";
            string pri = m.IsPrimary ? "Chính · " : string.Empty;
            return $"{pri}{m.WorkArea.Width}×{m.WorkArea.Height} · DPI {dpiPct}% · {hz}";
        }
    }

    public DisplayProfileItemViewModel? SelectedDisplayProfile
    {
        get => selectedDisplayProfile;
        set
        {
            if (!SetProperty(ref selectedDisplayProfile, value) || isSyncingFromRuntime || value is null)
                return;

            DisplayProfile? selected = runtime.SelectManualDisplayProfile(value.Id);
            if (selected is not null && SelectedMonitor is not null)
                ApplyMonitorPreferenceToUi(SelectedMonitor.Monitor);
        }
    }

    public bool AutoSwitchDisplayProfiles
    {
        get => runtime.AutoSwitchDisplayProfiles;
        set
        {
            if (runtime.AutoSwitchDisplayProfiles == value)
                return;

            runtime.SetAutoSwitchDisplayProfiles(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActiveProfileModeBadge));
        }
    }

    public bool NotifyOnDisplayProfileChange
    {
        get => runtime.NotifyOnDisplayProfileChange;
        set
        {
            if (runtime.NotifyOnDisplayProfileChange == value)
                return;

            runtime.UpdateGeneralSettings(notifyOnProfileChangeValue: value);
            OnPropertyChanged();
        }
    }

    public string ActiveTopologySummary
    {
        get => activeTopologySummary;
        private set => SetProperty(ref activeTopologySummary, value);
    }

    public string ActiveProfileModeBadge
    {
        get => activeProfileModeBadge;
        private set => SetProperty(ref activeProfileModeBadge, value);
    }

    public LayoutPresetItemViewModel? SelectedLayout
    {
        get => selectedLayout;
        set
        {
            if (!SetProperty(ref selectedLayout, value))
                return;

            if (!isSyncingFromRuntime && SelectedMonitor is not null && value is not null)
                runtime.UpdateMonitorPreference(SelectedMonitor.Monitor, value.Id, OuterGapDip, InnerGapDip, EnableAnimations, runtime.AnimationDurationMs);

            RebuildZoneAssignments();
            RecomputeCurrentPreview();
            RebuildWorkspaceCanvas();
            RaiseCommandStates();
        }
    }

    public int OuterGapDip
    {
        get => outerGapDip;
        set
        {
            int clamped = Math.Clamp(value, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
            if (!SetProperty(ref outerGapDip, clamped))
                return;

            if (!isSyncingFromRuntime && SelectedMonitor is not null && SelectedLayout is not null)
                runtime.UpdateMonitorPreference(SelectedMonitor.Monitor, SelectedLayout.Id, clamped, InnerGapDip, EnableAnimations, runtime.AnimationDurationMs);

            OnPropertyChanged(nameof(OuterGapPx));
            RecomputeAllPreviews();
            RebuildWorkspaceCanvas();
            RaiseCommandStates();
        }
    }

    public int InnerGapDip
    {
        get => innerGapDip;
        set
        {
            int clamped = Math.Clamp(value, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
            if (!SetProperty(ref innerGapDip, clamped))
                return;

            if (!isSyncingFromRuntime && SelectedMonitor is not null && SelectedLayout is not null)
                runtime.UpdateMonitorPreference(SelectedMonitor.Monitor, SelectedLayout.Id, OuterGapDip, clamped, EnableAnimations, runtime.AnimationDurationMs);

            OnPropertyChanged(nameof(InnerGapPx));
            RecomputeAllPreviews();
            RebuildWorkspaceCanvas();
            RaiseCommandStates();
        }
    }

    public int OuterGapPx => SelectedMonitor?.Monitor.Dpi.ScaleX(OuterGapDip) ?? OuterGapDip;
    public int InnerGapPx => SelectedMonitor?.Monitor.Dpi.ScaleX(InnerGapDip) ?? InnerGapDip;

    public ComputedLayout? CurrentPreviewLayout
    {
        get => currentPreviewLayout;
        private set => SetProperty(ref currentPreviewLayout, value);
    }

    public IReadOnlyDictionary<int, string>? ZoneLabels
    {
        get => zoneLabels;
        private set => SetProperty(ref zoneLabels, value);
    }

    public string? LayoutValidationError
    {
        get => layoutValidationError;
        private set
        {
            if (SetProperty(ref layoutValidationError, value))
                OnPropertyChanged(nameof(HasLayoutValidationError));
        }
    }

    public bool HasLayoutValidationError => !string.IsNullOrWhiteSpace(LayoutValidationError);

    public bool AllowRestoreMaximized
    {
        get => runtime.AllowRestoreMaximized;
        set
        {
            if (runtime.AllowRestoreMaximized == value)
                return;
            runtime.UpdateGeneralSettings(allowRestoreMaximizedValue: value);
            OnPropertyChanged();
        }
    }

    public bool EnableGlobalHotkeys
    {
        get => runtime.EnableGlobalHotkeys;
        set
        {
            if (runtime.EnableGlobalHotkeys == value)
                return;
            runtime.UpdateGeneralSettings(enableGlobalHotkeysValue: value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(HotkeyStatusMessage));
        }
    }

    public bool EnableShiftDragOverlay
    {
        get => runtime.EnableShiftDragOverlay;
        set
        {
            if (runtime.EnableShiftDragOverlay == value)
                return;
            runtime.UpdateGeneralSettings(enableShiftDragValue: value);
            OnPropertyChanged();
        }
    }

    public bool CloseToTray
    {
        get => runtime.CloseToTray;
        set
        {
            if (runtime.CloseToTray == value)
                return;
            runtime.UpdateGeneralSettings(closeToTrayValue: value);
            OnPropertyChanged();
        }
    }

    public bool HasShownCloseToTrayNotice => runtime.HasShownCloseToTrayNotice;

    public bool StartWithWindows
    {
        get => runtime.StartWithWindows;
        set
        {
            if (runtime.StartWithWindows == value)
                return;
            _ = runtime.TrySetStartWithWindows(value, out _);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowStartupConsentPrompt));
        }
    }

    public bool StartMinimizedToTray
    {
        get => runtime.StartMinimizedToTray;
        set
        {
            if (runtime.StartMinimizedToTray == value)
                return;
            runtime.UpdateGeneralSettings(startMinimizedValue: value);
            OnPropertyChanged();
        }
    }

    public bool EnableAnimations
    {
        get => runtime.EnableAnimations;
        set
        {
            if (runtime.EnableAnimations == value)
                return;

            runtime.UpdateGeneralSettings(enableAnimationsValue: value);
            if (!isSyncingFromRuntime && SelectedMonitor is not null && SelectedLayout is not null)
                runtime.UpdateMonitorPreference(SelectedMonitor.Monitor, SelectedLayout.Id, OuterGapDip, InnerGapDip, value, runtime.AnimationDurationMs);
            OnPropertyChanged();
        }
    }

    public AppThemeMode SelectedThemeMode
    {
        get => runtime.ThemeMode;
        set
        {
            if (runtime.ThemeMode == value)
                return;
            runtime.UpdateTheme(value, runtime.ColorPalette);
            OnPropertyChanged();
        }
    }

    public AppColorPalette SelectedColorPalette
    {
        get => runtime.ColorPalette;
        set
        {
            if (runtime.ColorPalette == value)
                return;
            runtime.UpdateTheme(runtime.ThemeMode, value);
            OnPropertyChanged();
        }
    }

    public string HotkeyStatusMessage => runtime.HotkeyStatusMessage;

    public string QuickLayoutHotkeyDisplay => GetHotkeyDisplay(HotkeyAction.QuickLayout);
    public string UndoHotkeyDisplay => GetHotkeyDisplay(HotkeyAction.Undo);
    public string SnapLeftHotkeyDisplay => GetHotkeyDisplay(HotkeyAction.SnapForegroundLeft);
    public string SnapRightHotkeyDisplay => GetHotkeyDisplay(HotkeyAction.SnapForegroundRight);

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
                RaiseCommandStates();
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public StatusSeverity StatusSeverity
    {
        get => statusSeverity;
        private set => SetProperty(ref statusSeverity, value);
    }

    public int EligibleWindowCount => Math.Max(0, WindowOptions.Count - 1);
    public bool HasEligibleWindows => EligibleWindowCount > 0;
    public bool CanUndo => !IsBusy && runtime.CanUndo;

    public bool CanApply =>
        !IsBusy
        && SelectedMonitor is not null
        && SelectedLayout is not null
        && !HasLayoutValidationError
        && ZoneAssignments.Any(z => z.SelectedWindow?.Identity is not null);

    public void InitializeInteraction(IntPtr windowHandle) => runtime.InitializeInteractionForHandle(windowHandle);
    public bool HandleWindowMessage(int msg, IntPtr wParam) => runtime.HandleWindowMessage(msg, wParam);
    public void DisposeInteraction() => Dispose();
    public void NotifyDisplayEnvironmentEvent(string reason) => runtime.NotifyDisplayEnvironmentEvent(reason);
    public DisplayTopologySnapshot FlushDisplayCoordinatorForTest() => runtime.FlushDisplayCoordinatorForTest();
    public void OnDisplayTopologyChanged() => runtime.RefreshMonitorsAndTopology(emitNotification: true);
    public void RefreshSystemThemeIfActive() => runtime.RefreshSystemThemeIfActive();
    public void ClearStatus() => SetStatus("Chọn bố cục và cửa sổ để sắp xếp.", StatusSeverity.Info);
    public void ApplyLoadedSettings(SettingsLoadResult loadResult) => runtime.ApplyLoadedSettings(loadResult);
    public void MarkCloseToTrayNoticeShown() => runtime.MarkCloseToTrayNoticeShown();
    public Task SaveSettingsNowAsync() => runtime.SaveSettingsNowAsync();
    public void OpenQuickLayoutPopup() => runtime.OpenQuickLayoutPopup();
    public HotkeyRegistrationResult UpdateHotkey(HotkeyAction action, HotkeyGesture gesture) => runtime.UpdateHotkey(action, gesture);
    public void ResetHotkeysToDefaults() => runtime.ResetHotkeysToDefaults();

    public void AddOrUpdateCustomLayout(LayoutDefinition definition)
    {
        runtime.AddOrUpdateCustomLayout(definition);
        SyncLayoutsFromRuntime(selectLayoutId: definition.Id);
        LayoutPresetItemViewModel? item = Layouts.FirstOrDefault(l =>
            string.Equals(l.Id, definition.Id, StringComparison.OrdinalIgnoreCase));
        if (item is not null)
        {
            selectedLayout = null;
            SelectedLayout = item;
        }
    }

    public Task<LayoutApplicationResult?> QuickApplyLayoutAsync(
        MonitorInfo targetMonitor,
        LayoutDefinition layout,
        IReadOnlyList<ZoneWindowAssignment> assignments) =>
        runtime.QuickApplyLayoutAsync(targetMonitor, layout, assignments);

    public Task<ForegroundSnapResult> QuickSnapForegroundAsync(LayoutDefinition layout, long foregroundHandle) =>
        runtime.SnapForegroundAsync(snapRight: false, explicitHandle: foregroundHandle);

    public void RefreshEnvironment()
    {
        runtime.RefreshMonitorsAndTopology(emitNotification: false);
        RefreshWindows();
        RecomputeAllPreviews();
        RebuildWorkspaceCanvas();
        RaiseCommandStates();
    }

    public void RefreshWindows()
    {
        IReadOnlyList<WindowCandidate> discovered = runtime.DiscoveryService.GetEligibleWindows();
        var previousByZone = ZoneAssignments.ToDictionary(z => z.ZoneIndex, z => z.SelectedWindow?.Identity);

        WindowOptions.Clear();
        WindowOptions.Add(WindowOptionItem.Empty);
        foreach (WindowCandidate entry in discovered)
        {
            string label = string.IsNullOrWhiteSpace(entry.Title)
                ? entry.ClassName
                : entry.Title;
            WindowOptions.Add(new WindowOptionItem(entry.Identity, label));
        }

        foreach (ZoneAssignmentItemViewModel zone in ZoneAssignments)
        {
            if (previousByZone.TryGetValue(zone.ZoneIndex, out WindowIdentity? prevId) && prevId is WindowIdentity id)
            {
                WindowOptionItem? match = WindowOptions.FirstOrDefault(w =>
                    w.Identity is WindowIdentity cur && cur.Matches(id));
                zone.SetSelectedWindowSilently(match ?? WindowOptionItem.Empty);
            }
        }

        OnPropertyChanged(nameof(EligibleWindowCount));
        OnPropertyChanged(nameof(HasEligibleWindows));
        UpdateZoneLabels();
        RaiseCommandStates();
    }

    public void AutoAssignWindows()
    {
        RefreshWindows();
        WindowOptionItem[] candidates = WindowOptions.Where(w => w.Identity is not null).ToArray();
        int idx = 0;
        foreach (ZoneAssignmentItemViewModel zone in ZoneAssignments)
        {
            zone.SetSelectedWindowSilently(idx < candidates.Length ? candidates[idx] : WindowOptionItem.Empty);
            idx++;
        }

        UpdateZoneLabels();
        RaiseCommandStates();
    }

    public void AssignWindowToZone(int zoneIndex, WindowOptionItem? windowOption)
    {
        ZoneAssignmentItemViewModel? zone = ZoneAssignments.FirstOrDefault(z => z.ZoneIndex == zoneIndex);
        if (zone is null)
            return;

        zone.SelectedWindow = windowOption ?? WindowOptionItem.Empty;
    }

    public void ResetGaps()
    {
        OuterGapDip = LayoutDefaults.OuterGapDip;
        InnerGapDip = LayoutDefaults.InnerGapDip;
        SetStatus("Đã đặt lại khoảng cách mặc định (14 / 12 DIP).", StatusSeverity.Info);
    }

    internal async Task ApplyAsync()
    {
        if (!CanApply || SelectedMonitor is null || SelectedLayout is null)
            return;

        ZoneWindowAssignment[] assignments = ZoneAssignments
            .Where(z => z.SelectedWindow?.Identity is not null)
            .Select(z => new ZoneWindowAssignment(z.ZoneIndex, z.SelectedWindow!.Identity!.Value))
            .ToArray();

        if (assignments.Length == 0)
        {
            SetStatus("Hãy chọn ít nhất một cửa sổ để sắp xếp.", StatusSeverity.Warning);
            return;
        }

        IsBusy = true;
        try
        {
            var gaps = new GapSettings(OuterGapDip, InnerGapDip);
            LayoutApplicationResult result = await runtime.ApplyLayoutAsync(
                SelectedMonitor.Monitor,
                SelectedLayout.Definition,
                gaps,
                assignments,
                EnableAnimations);

            if (!result.ValidationSucceeded || result.PlacementResult is null)
            {
                SetStatus(result.ErrorMessage ?? "Không thể áp dụng bố cục.", StatusSeverity.Error);
                return;
            }

            IReadOnlyList<WindowPlacementOutcome> outcomes = result.PlacementResult.Outcomes;
            int exactCount = outcomes.Count(o => o.Status == PlacementStatus.ExactSuccess);
            int partialCount = outcomes.Count(o => o.Status == PlacementStatus.PartialOrDegraded);
            int failedOrSkipped = outcomes.Count - exactCount - partialCount;

            if (failedOrSkipped == 0 && partialCount == 0)
                SetStatus($"Đã sắp xếp thành công {exactCount} cửa sổ theo bố cục {SelectedLayout.Name}.", StatusSeverity.Success);
            else if (exactCount + partialCount > 0)
                SetStatus($"Đã đặt {exactCount + partialCount}/{outcomes.Count} cửa sổ ({failedOrSkipped} bỏ qua/lỗi).", StatusSeverity.Warning);
            else
                SetStatus("Không đặt được cửa sổ nào; các cửa sổ không đủ điều kiện hoặc đã bị từ chối.", StatusSeverity.Warning);
        }
        finally
        {
            IsBusy = false;
            RefreshWindows();
            RaiseCommandStates();
        }
    }

    internal async Task UndoAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            await runtime.UndoAsync();
        }
        finally
        {
            IsBusy = false;
            RefreshWindows();
            RaiseCommandStates();
        }
    }

    public void DuplicateSelectedLayout()
    {
        if (SelectedLayout is null)
            return;

        LayoutDefinition clone = LayoutPresetManager.Duplicate(
            SelectedLayout.Definition,
            Layouts.Select(l => l.Definition));
        AddOrUpdateCustomLayout(clone);
        SetStatus($"Đã tạo bản sao bố cục \"{clone.Name}\".", StatusSeverity.Success);
    }

    public bool DeleteSelectedCustomLayout()
    {
        if (SelectedLayout is null || SelectedLayout.Definition.IsBuiltIn)
            return false;

        string removedId = SelectedLayout.Id;
        string removedName = SelectedLayout.Name;
        if (!runtime.RemoveCustomLayout(removedId))
            return false;

        SyncLayoutsFromRuntime(selectLayoutId: BuiltInLayouts.Default.Id);
        SetStatus($"Đã xóa bố cục tùy chỉnh \"{removedName}\".", StatusSeverity.Info);
        return true;
    }

    public void SelectMonitor(MonitorInfo monitor)
    {
        MonitorOptionItem? match = Monitors.FirstOrDefault(m =>
            string.Equals(m.Monitor.Id, monitor.Id, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            SelectedMonitor = match;
    }

    private void OpenCreateCustomLayoutDialog()
    {
        if (SelectedMonitor is null)
            return;

        var dialog = new CustomLayoutEditorWindow(
            SelectedMonitor.Monitor,
            new GapSettings(OuterGapDip, InnerGapDip),
            SelectedThemeMode,
            null)
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true && dialog.ResultDefinition is not null)
        {
            AddOrUpdateCustomLayout(dialog.ResultDefinition);
            SetStatus($"Đã lưu bố cục tùy chỉnh \"{dialog.ResultDefinition.Name}\".", StatusSeverity.Success);
        }
    }

    private void OpenEditCustomLayoutDialog()
    {
        if (SelectedMonitor is null || SelectedLayout is null || SelectedLayout.Definition.IsBuiltIn)
            return;

        var dialog = new CustomLayoutEditorWindow(
            SelectedMonitor.Monitor,
            new GapSettings(OuterGapDip, InnerGapDip),
            SelectedThemeMode,
            SelectedLayout.Definition)
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true && dialog.ResultDefinition is not null)
        {
            AddOrUpdateCustomLayout(dialog.ResultDefinition);
            SetStatus($"Đã cập nhật bố cục \"{dialog.ResultDefinition.Name}\".", StatusSeverity.Success);
        }
    }

    private void ConfirmAndDeleteSelectedCustomLayout()
    {
        if (SelectedLayout is null || SelectedLayout.Definition.IsBuiltIn)
            return;

        MessageBoxResult confirm = MessageBox.Show(
            Application.Current?.MainWindow,
            $"Bạn có chắc muốn xóa bố cục tùy chỉnh \"{SelectedLayout.Name}\"?",
            "Xác nhận xóa bố cục",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm == MessageBoxResult.Yes)
            DeleteSelectedCustomLayout();
    }

    private void SyncAllFromRuntime()
    {
        isSyncingFromRuntime = true;
        try
        {
            SyncLayoutsFromRuntime(selectLayoutId: runtime.SelectedLayoutId);
            SyncMonitorsFromRuntime();
            SyncProfilesFromRuntime();

            if (SelectedMonitor is not null)
                ApplyMonitorPreferenceToUi(SelectedMonitor.Monitor);

            RebuildZoneAssignments();
        }
        finally
        {
            isSyncingFromRuntime = false;
        }

        RecomputeAllPreviews();
        RebuildWorkspaceCanvas();
        RaiseHotkeyDisplayProperties();
        RaiseAllSettingsProperties();
        RaiseCommandStates();
    }

    private void SyncLayoutsFromRuntime(string? selectLayoutId)
    {
        IReadOnlyList<LayoutDefinition> defs = runtime.GetLayoutsSnapshot();
        Layouts.Clear();
        foreach (LayoutDefinition d in defs)
            Layouts.Add(new LayoutPresetItemViewModel(d));

        LayoutPresetItemViewModel? match = Layouts.FirstOrDefault(l =>
            !string.IsNullOrWhiteSpace(selectLayoutId)
            && string.Equals(l.Id, selectLayoutId, StringComparison.OrdinalIgnoreCase))
            ?? Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id)
            ?? Layouts.FirstOrDefault();

        selectedLayout = match;
        OnPropertyChanged(nameof(SelectedLayout));
    }

    private void SyncMonitorsFromRuntime()
    {
        string? prevMonitorId = SelectedMonitor?.Monitor.Id;
        Monitors.Clear();
        foreach (MonitorInfo m in runtime.CurrentMonitors)
            Monitors.Add(MonitorOptionItem.FromMonitor(m));

        MonitorOptionItem? next = Monitors.FirstOrDefault(m =>
            !string.IsNullOrWhiteSpace(prevMonitorId)
            && string.Equals(m.Monitor.Id, prevMonitorId, StringComparison.OrdinalIgnoreCase))
            ?? Monitors.FirstOrDefault(m => m.Monitor.IsPrimary)
            ?? Monitors.FirstOrDefault();

        selectedMonitor = next;
        OnPropertyChanged(nameof(SelectedMonitor));
        OnPropertyChanged(nameof(SelectedMonitorTitle));
        OnPropertyChanged(nameof(SelectedMonitorSpecs));

        DisplayTopologySnapshot topology = runtime.CurrentTopology;
        var tags = new List<string> { topology.DisplayName, $"{topology.ActiveMonitors.Count} màn hình" };
        if (topology.HasMixedDpi) tags.Add("Mixed DPI");
        if (topology.HasMixedRefreshRate) tags.Add("Mixed Hz");
        ActiveTopologySummary = string.Join(" · ", tags);
    }

    private void SyncProfilesFromRuntime()
    {
        DisplayProfiles.Clear();
        foreach (DisplayProfile p in runtime.ProfileManager.Profiles)
            DisplayProfiles.Add(new DisplayProfileItemViewModel(p.Id, p.Name, p.TopologyKind));

        string? activeId = runtime.ProfileManager.ActiveProfileId;
        selectedDisplayProfile = DisplayProfiles.FirstOrDefault(p =>
            string.Equals(p.Id, activeId, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(SelectedDisplayProfile));
        ActiveProfileModeBadge = runtime.AutoSwitchDisplayProfiles ? "Tự động" : "Thủ công";
    }

    private void ApplyMonitorPreferenceToUi(MonitorInfo monitor)
    {
        MonitorPlacementContext ctx = runtime.ResolveEffectiveContext(monitor);
        bool prevSync = isSyncingFromRuntime;
        isSyncingFromRuntime = true;
        try
        {
            outerGapDip = ctx.Gaps.OuterGapDip;
            innerGapDip = ctx.Gaps.InnerGapDip;
            OnPropertyChanged(nameof(OuterGapDip));
            OnPropertyChanged(nameof(InnerGapDip));
            OnPropertyChanged(nameof(OuterGapPx));
            OnPropertyChanged(nameof(InnerGapPx));
            OnPropertyChanged(nameof(EnableAnimations));

            LayoutPresetItemViewModel? match = Layouts.FirstOrDefault(l =>
                string.Equals(l.Id, ctx.Layout.Id, StringComparison.OrdinalIgnoreCase))
                ?? Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id)
                ?? Layouts.FirstOrDefault();

            if (match is not null && !ReferenceEquals(match, SelectedLayout))
            {
                selectedLayout = match;
                OnPropertyChanged(nameof(SelectedLayout));
                RebuildZoneAssignments();
            }
        }
        finally
        {
            isSyncingFromRuntime = prevSync;
        }
    }

    private void RebuildWorkspaceCanvas()
    {
        WorkspaceMonitors.Clear();
        IReadOnlyList<MonitorInfo> monitors = runtime.CurrentMonitors;
        if (monitors.Count == 0)
            return;

        int minX = monitors.Min(m => m.MonitorBounds.Left);
        int minY = monitors.Min(m => m.MonitorBounds.Top);
        int maxX = monitors.Max(m => m.MonitorBounds.Right);
        int maxY = monitors.Max(m => m.MonitorBounds.Bottom);

        double totalW = Math.Max(1, maxX - minX);
        double totalH = Math.Max(1, maxY - minY);
        const double canvasTargetW = 540.0;
        const double canvasTargetH = 250.0;
        double scale = Math.Min(canvasTargetW / totalW, canvasTargetH / totalH);

        double usedW = totalW * scale;
        double usedH = totalH * scale;
        double offsetX = (canvasTargetW - usedW) / 2.0;
        double offsetY = (canvasTargetH - usedH) / 2.0;

        foreach (MonitorInfo m in monitors)
        {
            bool isSel = SelectedMonitor is not null && string.Equals(SelectedMonitor.Monitor.Id, m.Id, StringComparison.OrdinalIgnoreCase);
            MonitorPlacementContext ctx = isSel && SelectedLayout is not null
                ? new MonitorPlacementContext(SelectedLayout.Definition, new GapSettings(OuterGapDip, InnerGapDip), EnableAnimations, runtime.AnimationDurationMs)
                : runtime.ResolveEffectiveContext(m);

            LayoutComputationResult comp = LayoutEngine.Compute(ctx.Layout, ctx.Gaps, m.WorkArea, m.Dpi);
            int dpiPct = (int)Math.Round(m.Dpi.DpiX * 100.0 / SnapSpace.Core.Geometry.DpiScale.StandardDpi);
            string hz = m.RefreshRateHz > 0 ? $"{(int)Math.Round(m.RefreshRateHz)} Hz" : "? Hz";
            string title = !string.IsNullOrWhiteSpace(m.FriendlyName) ? m.FriendlyName : m.DeviceName;
            string resText = $"{m.WorkArea.Width}×{m.WorkArea.Height}";
            string metrics = $"{dpiPct}% · {hz}";

            WorkspaceMonitors.Add(new WorkspaceMonitorCanvasItem(
                m,
                title,
                resText,
                metrics,
                ctx.Layout.Name,
                m.IsPrimary,
                isSel,
                offsetX + (m.MonitorBounds.Left - minX) * scale,
                offsetY + (m.MonitorBounds.Top - minY) * scale,
                Math.Max(70.0, m.MonitorBounds.Width * scale),
                Math.Max(46.0, m.MonitorBounds.Height * scale),
                comp.IsSuccess ? comp.Layout : null));
        }
    }

    private void RebuildZoneAssignments()
    {
        var previous = ZoneAssignments.ToDictionary(z => z.ZoneIndex, z => z.SelectedWindow);
        ZoneAssignments.Clear();

        if (SelectedLayout is null)
            return;

        for (int i = 0; i < SelectedLayout.ZoneCount; i++)
        {
            var item = new ZoneAssignmentItemViewModel(i, OnZoneSelectionChanged);
            if (previous.TryGetValue(i, out WindowOptionItem? prev) && prev is not null && WindowOptions.Contains(prev))
                item.SetSelectedWindowSilently(prev);
            ZoneAssignments.Add(item);
        }

        UpdateZoneLabels();
        RaiseCommandStates();
    }

    private void OnZoneSelectionChanged(ZoneAssignmentItemViewModel changedZone, WindowOptionItem? selected)
    {
        if (selected?.Identity is WindowIdentity chosenId)
        {
            foreach (ZoneAssignmentItemViewModel other in ZoneAssignments)
            {
                if (!ReferenceEquals(other, changedZone)
                    && other.SelectedWindow?.Identity is WindowIdentity otherId
                    && otherId.Handle == chosenId.Handle)
                {
                    other.SetSelectedWindowSilently(WindowOptionItem.Empty);
                }
            }
        }

        UpdateZoneLabels();
        RaiseCommandStates();
    }

    private void UpdateZoneLabels()
    {
        var dict = new Dictionary<int, string>();
        foreach (ZoneAssignmentItemViewModel z in ZoneAssignments)
        {
            if (z.SelectedWindow?.Identity is not null)
                dict[z.ZoneIndex] = z.SelectedWindow.DisplayName;
        }

        ZoneLabels = dict;
    }

    private void RecomputeAllPreviews()
    {
        MonitorInfo? targetMonitor = SelectedMonitor?.Monitor;
        var gaps = new GapSettings(OuterGapDip, InnerGapDip);
        PhysicalRect previewArea = targetMonitor?.WorkArea ?? new PhysicalRect(0, 0, 1920, 1080);
        SnapSpace.Core.Geometry.DpiScale previewDpi = targetMonitor?.Dpi ?? SnapSpace.Core.Geometry.DpiScale.Standard;
        foreach (LayoutPresetItemViewModel item in Layouts)
        {
            LayoutComputationResult comp = LayoutEngine.Compute(item.Definition, gaps, previewArea, previewDpi);
            item.PreviewLayout = comp.IsSuccess ? comp.Layout : null;
        }

        RecomputeCurrentPreview();
    }

    private void RecomputeCurrentPreview()
    {
        if (SelectedMonitor is null || SelectedLayout is null)
        {
            CurrentPreviewLayout = null;
            LayoutValidationError = null;
            return;
        }

        var gaps = new GapSettings(OuterGapDip, InnerGapDip);
        LayoutComputationResult result = LayoutEngine.Compute(
            SelectedLayout.Definition,
            gaps,
            SelectedMonitor.Monitor.WorkArea,
            SelectedMonitor.Monitor.Dpi);

        if (result.IsSuccess && result.Layout is not null)
        {
            CurrentPreviewLayout = result.Layout;
            LayoutValidationError = null;
        }
        else
        {
            CurrentPreviewLayout = null;
            LayoutValidationError = result.ErrorMessage ?? "Khoảng cách quá lớn so với kích thước màn hình.";
        }
    }

    private string GetHotkeyDisplay(HotkeyAction action)
    {
        IReadOnlyDictionary<HotkeyAction, HotkeyGesture> map = runtime.GetHotkeysSnapshot();
        return map.TryGetValue(action, out HotkeyGesture g) ? g.FormatDisplay() : string.Empty;
    }

    private void RaiseHotkeyDisplayProperties()
    {
        OnPropertyChanged(nameof(QuickLayoutHotkeyDisplay));
        OnPropertyChanged(nameof(UndoHotkeyDisplay));
        OnPropertyChanged(nameof(SnapLeftHotkeyDisplay));
        OnPropertyChanged(nameof(SnapRightHotkeyDisplay));
        OnPropertyChanged(nameof(HotkeyStatusMessage));
    }

    private void RaiseAllSettingsProperties()
    {
        OnPropertyChanged(nameof(SelectedThemeMode));
        OnPropertyChanged(nameof(SelectedColorPalette));
        OnPropertyChanged(nameof(AllowRestoreMaximized));
        OnPropertyChanged(nameof(EnableGlobalHotkeys));
        OnPropertyChanged(nameof(EnableShiftDragOverlay));
        OnPropertyChanged(nameof(CloseToTray));
        OnPropertyChanged(nameof(StartWithWindows));
        OnPropertyChanged(nameof(StartMinimizedToTray));
        OnPropertyChanged(nameof(EnableAnimations));
        OnPropertyChanged(nameof(AutoSwitchDisplayProfiles));
        OnPropertyChanged(nameof(NotifyOnDisplayProfileChange));
        OnPropertyChanged(nameof(ShowStartupConsentPrompt));
    }

    private void RaiseCommandStates()
    {
        RefreshCommand.RaiseCanExecuteChanged();
        AutoAssignCommand.RaiseCanExecuteChanged();
        ResetGapsCommand.RaiseCanExecuteChanged();
        ApplyCommand.RaiseCanExecuteChanged();
        UndoCommand.RaiseCanExecuteChanged();
        CreateCustomLayoutCommand.RaiseCanExecuteChanged();
        DuplicateLayoutCommand.RaiseCanExecuteChanged();
        EditCustomLayoutCommand.RaiseCanExecuteChanged();
        DeleteCustomLayoutCommand.RaiseCanExecuteChanged();
        ResetHotkeysCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanEditSelectedLayout));
        OnPropertyChanged(nameof(CanDeleteSelectedLayout));
    }

    private void SetStatus(string message, StatusSeverity severity)
    {
        StatusMessage = message;
        StatusSeverity = severity;
    }

    private void OnRuntimeStateChanged(object? sender, EventArgs e)
    {
        if (disposed)
            return;

        if (uiDispatcher is not null && !uiDispatcher.CheckAccess())
            uiDispatcher.BeginInvoke(SyncAllFromRuntime);
        else
            SyncAllFromRuntime();
    }

    private void OnRuntimeThemeChanged(object? sender, (AppThemeMode ThemeMode, AppColorPalette Palette) args)
    {
        if (disposed)
            return;
        ThemeChanged?.Invoke(this, args.ThemeMode);
    }

    private void OnRuntimeDisplayProfileNotification(object? sender, (string Title, string Message) args)
    {
        if (!disposed)
            DisplayProfileNotificationRequested?.Invoke(this, args);
    }

    private void OnRuntimeExitRequested(object? sender, EventArgs e)
    {
        if (!disposed)
            ExitRequested?.Invoke(this, e);
    }

    private void OnRuntimeStatusChanged(object? sender, (string Message, StatusSeverity Severity) args)
    {
        if (disposed)
            return;

        if (uiDispatcher is not null && !uiDispatcher.CheckAccess())
            uiDispatcher.BeginInvoke(() => SetStatus(args.Message, args.Severity));
        else
            SetStatus(args.Message, args.Severity);
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        runtime.StateChanged -= OnRuntimeStateChanged;
        runtime.ThemeChanged -= OnRuntimeThemeChanged;
        runtime.DisplayProfileNotificationRequested -= OnRuntimeDisplayProfileNotification;
        runtime.ExitRequested -= OnRuntimeExitRequested;
        runtime.StatusChanged -= OnRuntimeStatusChanged;

        if (ownsRuntime)
            runtime.Dispose();
    }
}
