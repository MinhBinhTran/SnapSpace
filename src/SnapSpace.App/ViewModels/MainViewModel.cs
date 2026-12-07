using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using SnapSpace.App.Themes;
using SnapSpace.App.Windows;
using SnapSpace.Core;
using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Display;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Integration;

namespace SnapSpace.App.ViewModels;

internal enum AppTab
{
    Layouts,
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
        int hz = (int)Math.Round(monitor.RefreshRateHz);
        string label = $"{namePart}{primaryTag}{connPart} · {monitor.WorkArea.Width}×{monitor.WorkArea.Height}{oriTag} · {scalePercent}% · {hz} Hz";
        return new MonitorOptionItem(monitor, label);
    }
}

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

internal sealed class MainViewModel : ObservableObject
{
    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly WindowPlacementService placementService;
    private readonly LayoutApplicationService layoutApplicationService;
    private readonly ForegroundSnapService foregroundSnapService;
    private readonly GlobalHotkeyService hotkeyService;
    private readonly SettingsStore? settingsStore;
    private readonly StartupRegistrationService? startupService;
    private readonly DispatcherTimer? saveDebounceTimer;
    private readonly DisplayProfileManager profileManager = new();
    private readonly DisplayChangeCoordinator displayChangeCoordinator;
    private CancellationTokenSource? activePlacementCts;
    private DragMoveMonitorService? dragMoveMonitorService;
    private ZoneOverlayWindow? zoneOverlayWindow;
    private QuickLayoutWindow? quickLayoutWindow;
    private IntPtr hostWindowHandle;

    private AppTab activeTab = AppTab.Layouts;
    private MonitorOptionItem? selectedMonitor;
    private LayoutPresetItemViewModel? selectedLayout;
    private DisplayProfileItemViewModel? selectedDisplayProfile;
    private bool autoSwitchDisplayProfiles = true;
    private bool notifyOnDisplayProfileChange;
    private string activeTopologySummary = "Đang nhận diện cấu hình màn hình...";
    private string activeProfileModeBadge = "Tự động";
    private bool isApplyingProfilePreferences;
    private int outerGapDip = LayoutDefaults.OuterGapDip;
    private int innerGapDip = LayoutDefaults.InnerGapDip;
    private ComputedLayout? currentPreviewLayout;
    private IReadOnlyDictionary<int, string>? zoneLabels;
    private string? layoutValidationError;
    private bool allowRestoreMaximized;
    private bool enableGlobalHotkeys = true;
    private bool enableShiftDragOverlay = true;
    private bool closeToTray = true;
    private bool hasShownCloseToTrayNotice;
    private bool startWithWindows;
    private bool startMinimizedToTray = true;
    private bool enableAnimations = true;
    private readonly Dictionary<string, string> preferredLayoutByMonitor = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<HotkeyAction, HotkeyGesture> configuredHotkeys = new(HotkeyDefaults.All);
    private IDisposable? systemThemeSubscription;
    private long lastAppliedOverlaySequence;
    private bool hasCompletedStartupConsent;
    private bool isSettingsWriteProtected;
    private bool suppressSaveScheduling;
    private string hotkeyStatusMessage = "Phím tắt mặc định: Ctrl+Alt+Space (Quick Layout), Ctrl+Alt+Z (Hoàn tác), Ctrl+Alt+Left/Right.";
    private AppThemeMode selectedThemeMode = AppThemeMode.Dark;
    private bool isBusy;
    private string statusMessage = "Chọn bố cục và cửa sổ để sắp xếp.";
    private StatusSeverity statusSeverity = StatusSeverity.Info;

    public MainViewModel()
        : this(new Win32WindowPlatform(), null, null)
    {
    }

    public MainViewModel(
        IWindowPlatform platform,
        SettingsStore? settingsStore = null,
        StartupRegistrationService? startupService = null,
        IHotkeyPlatform? hotkeyPlatform = null)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.settingsStore = settingsStore;
        this.startupService = startupService;
        discoveryService = new WindowDiscoveryService(this.platform);
        placementService = new WindowPlacementService(
            this.platform,
            discoveryService,
            new WindowPlacementOptions(EnableAnimations: enableAnimations));
        layoutApplicationService = new LayoutApplicationService(placementService);
        foregroundSnapService = new ForegroundSnapService(this.platform, discoveryService, layoutApplicationService);
        hotkeyService = new GlobalHotkeyService(hotkeyPlatform);
        hotkeyService.HotkeyPressed += OnHotkeyPressed;

        displayChangeCoordinator = new DisplayChangeCoordinator(
            this.platform,
            OnSettledTopologyChanged,
            CancelActiveOperationsForTopologyChange);

        if (Application.Current is not null)
        {
            systemThemeSubscription = ThemeManager.SubscribeSystemThemeChanges(() =>
            {
                Application.Current?.Dispatcher.BeginInvoke(RefreshSystemThemeIfActive);
            });
            SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
        }

        if (this.settingsStore is not null && Application.Current is not null)
        {
            saveDebounceTimer = new DispatcherTimer(DispatcherPriority.Background, Application.Current.Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(350)
            };
            saveDebounceTimer.Tick += async (_, _) =>
            {
                saveDebounceTimer.Stop();
                await SaveSettingsNowAsync();
            };
        }

        if (this.startupService is not null)
            startWithWindows = this.startupService.IsEnabled();

        Monitors = new ObservableCollection<MonitorOptionItem>();
        DisplayProfiles = new ObservableCollection<DisplayProfileItemViewModel>();
        Layouts = new ObservableCollection<LayoutPresetItemViewModel>(
            BuiltInLayouts.All.Select(layout => new LayoutPresetItemViewModel(layout)));
        WindowOptions = new ObservableCollection<WindowOptionItem> { WindowOptionItem.Empty };
        ZoneAssignments = new ObservableCollection<ZoneAssignmentItemViewModel>();
        ThemeOptions = new ObservableCollection<ThemeOptionItem>
        {
            new(AppThemeMode.Dark, "Tối (Mặc định)"),
            new(AppThemeMode.Light, "Sáng"),
            new(AppThemeMode.System, "Theo hệ thống")
        };

        RefreshCommand = new RelayCommand(RefreshEnvironment, () => !IsBusy);
        AutoAssignCommand = new RelayCommand(AutoAssignWindows, () => !IsBusy && HasEligibleWindows);
        ResetGapsCommand = new RelayCommand(ResetGaps, () => !IsBusy);
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, () => CanApply);
        UndoCommand = new AsyncRelayCommand(UndoAsync, () => CanUndo);
        SelectLayoutsTabCommand = new RelayCommand(() => ActiveTab = AppTab.Layouts);
        SelectSettingsTabCommand = new RelayCommand(() => ActiveTab = AppTab.Settings);
        ExitApplicationCommand = new RelayCommand(() => ExitRequested?.Invoke(this, EventArgs.Empty));
        CreateCustomLayoutCommand = new RelayCommand(OpenCreateCustomLayoutDialog, () => !IsBusy && SelectedMonitor is not null);
        DuplicateLayoutCommand = new RelayCommand(DuplicateSelectedLayout, () => !IsBusy && SelectedLayout is not null);
        EditCustomLayoutCommand = new RelayCommand(OpenEditCustomLayoutDialog, () => CanEditSelectedLayout);
        DeleteCustomLayoutCommand = new RelayCommand(ConfirmAndDeleteSelectedCustomLayout, () => CanDeleteSelectedLayout);
        ResetHotkeysCommand = new RelayCommand(ResetHotkeysToDefaults, () => !IsBusy);
        AcceptStartupConsentCommand = new RelayCommand(() => CompleteStartupConsent(enableStartup: true));
        DeclineStartupConsentCommand = new RelayCommand(() => CompleteStartupConsent(enableStartup: false));

        selectedLayout = Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id) ?? Layouts[0];
        RefreshEnvironment();
        ResolveAndApplyDisplayProfile(emitNotification: false);
    }

    public event EventHandler<AppThemeMode>? ThemeChanged;
    public event EventHandler? ExitRequested;
    public event EventHandler<(string Title, string Message)>? DisplayProfileNotificationRequested;

    public ObservableCollection<MonitorOptionItem> Monitors { get; }
    public ObservableCollection<DisplayProfileItemViewModel> DisplayProfiles { get; }
    public ObservableCollection<LayoutPresetItemViewModel> Layouts { get; }
    public ObservableCollection<WindowOptionItem> WindowOptions { get; }
    public ObservableCollection<ZoneAssignmentItemViewModel> ZoneAssignments { get; }
    public ObservableCollection<ThemeOptionItem> ThemeOptions { get; }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand AutoAssignCommand { get; }
    public RelayCommand ResetGapsCommand { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public AsyncRelayCommand UndoCommand { get; }
    public RelayCommand SelectLayoutsTabCommand { get; }
    public RelayCommand SelectSettingsTabCommand { get; }
    public RelayCommand ExitApplicationCommand { get; }
    public RelayCommand CreateCustomLayoutCommand { get; }
    public RelayCommand DuplicateLayoutCommand { get; }
    public RelayCommand EditCustomLayoutCommand { get; }
    public RelayCommand DeleteCustomLayoutCommand { get; }
    public RelayCommand ResetHotkeysCommand { get; }
    public RelayCommand AcceptStartupConsentCommand { get; }
    public RelayCommand DeclineStartupConsentCommand { get; }

    public bool CanEditSelectedLayout => !IsBusy && SelectedLayout is { Definition.IsBuiltIn: false };
    public bool CanDeleteSelectedLayout => CanEditSelectedLayout;
    public bool ShowStartupConsentPrompt => !StartWithWindows && !hasCompletedStartupConsent;

    public AppTab ActiveTab
    {
        get => activeTab;
        set
        {
            if (!SetProperty(ref activeTab, value))
                return;

            OnPropertyChanged(nameof(IsLayoutsTab));
            OnPropertyChanged(nameof(IsSettingsTab));
        }
    }

    public bool IsLayoutsTab => ActiveTab == AppTab.Layouts;
    public bool IsSettingsTab => ActiveTab == AppTab.Settings;

    public MonitorOptionItem? SelectedMonitor
    {
        get => selectedMonitor;
        set
        {
            if (!SetProperty(ref selectedMonitor, value))
                return;

            if (value is not null && !suppressSaveScheduling && !isApplyingProfilePreferences)
            {
                if (profileManager.ActiveProfile is DisplayProfile activeProfile)
                {
                    ApplyMonitorPreferenceToUi(activeProfile, value.Monitor);
                }
                else
                {
                    string preferredId = LayoutPresetManager.ResolvePreferredLayoutId(
                        value.Monitor.Id,
                        preferredLayoutByMonitor,
                        Layouts.Select(l => l.Definition).ToArray(),
                        SelectedLayout?.Id);

                    LayoutPresetItemViewModel? match = Layouts.FirstOrDefault(l =>
                        string.Equals(l.Id, preferredId, StringComparison.OrdinalIgnoreCase));
                    if (match is not null && !ReferenceEquals(match, SelectedLayout))
                    {
                        selectedLayout = match;
                        OnPropertyChanged(nameof(SelectedLayout));
                        RebuildZoneAssignments();
                    }
                }
            }

            RecomputeAllPreviews();
            OnPropertyChanged(nameof(OuterGapPx));
            OnPropertyChanged(nameof(InnerGapPx));
            RaiseCommandStates();
        }
    }

    public DisplayProfileItemViewModel? SelectedDisplayProfile
    {
        get => selectedDisplayProfile;
        set
        {
            if (!SetProperty(ref selectedDisplayProfile, value) || value is null || isApplyingProfilePreferences || suppressSaveScheduling)
                return;

            DisplayProfile? selected = profileManager.SelectManualProfile(value.Id);
            if (selected is not null)
            {
                if (AutoSwitchDisplayProfiles)
                {
                    autoSwitchDisplayProfiles = false;
                    profileManager.AutoSwitchEnabled = false;
                    OnPropertyChanged(nameof(AutoSwitchDisplayProfiles));
                }

                ActiveProfileModeBadge = "Thủ công";
                if (SelectedMonitor is not null)
                    ApplyMonitorPreferenceToUi(selected, SelectedMonitor.Monitor);
                ScheduleSettingsSave();
                SetStatus($"Đã chuyển sang hồ sơ \"{selected.Name}\" (không tự ý di chuyển cửa sổ).", StatusSeverity.Info);
            }
        }
    }

    public bool AutoSwitchDisplayProfiles
    {
        get => autoSwitchDisplayProfiles;
        set
        {
            if (!SetProperty(ref autoSwitchDisplayProfiles, value))
                return;

            profileManager.AutoSwitchEnabled = value;
            ActiveProfileModeBadge = value ? "Tự động" : "Thủ công";
            if (value && !suppressSaveScheduling)
            {
                profileManager.ManualProfileId = null;
                ResolveAndApplyDisplayProfile(emitNotification: false);
            }
            ScheduleSettingsSave();
        }
    }

    public bool NotifyOnDisplayProfileChange
    {
        get => notifyOnDisplayProfileChange;
        set
        {
            if (!SetProperty(ref notifyOnDisplayProfileChange, value))
                return;

            ScheduleSettingsSave();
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

            if (value is not null && SelectedMonitor is not null && !suppressSaveScheduling && !isApplyingProfilePreferences)
            {
                preferredLayoutByMonitor[SelectedMonitor.Monitor.Id] = value.Id;
                PersistCurrentMonitorPreferenceToProfile();
            }

            RebuildZoneAssignments();
            RecomputeCurrentPreview();
            RaiseCommandStates();
            ScheduleSettingsSave();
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

            if (!suppressSaveScheduling && !isApplyingProfilePreferences)
                PersistCurrentMonitorPreferenceToProfile();

            OnPropertyChanged(nameof(OuterGapPx));
            RecomputeAllPreviews();
            RaiseCommandStates();
            ScheduleSettingsSave();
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

            if (!suppressSaveScheduling && !isApplyingProfilePreferences)
                PersistCurrentMonitorPreferenceToProfile();

            OnPropertyChanged(nameof(InnerGapPx));
            RecomputeAllPreviews();
            RaiseCommandStates();
            ScheduleSettingsSave();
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
            if (!SetProperty(ref layoutValidationError, value))
                return;

            OnPropertyChanged(nameof(HasLayoutValidationError));
        }
    }

    public bool HasLayoutValidationError => !string.IsNullOrWhiteSpace(LayoutValidationError);

    public bool AllowRestoreMaximized
    {
        get => allowRestoreMaximized;
        set
        {
            if (!SetProperty(ref allowRestoreMaximized, value))
                return;

            RefreshWindows();
            ScheduleSettingsSave();
        }
    }

    public bool EnableGlobalHotkeys
    {
        get => enableGlobalHotkeys;
        set
        {
            if (!SetProperty(ref enableGlobalHotkeys, value))
                return;

            ApplyHotkeyState();
            ScheduleSettingsSave();
        }
    }

    public bool EnableShiftDragOverlay
    {
        get => enableShiftDragOverlay;
        set
        {
            if (!SetProperty(ref enableShiftDragOverlay, value))
                return;

            ApplyDragMonitorState();
            ScheduleSettingsSave();
        }
    }

    public bool CloseToTray
    {
        get => closeToTray;
        set
        {
            if (!SetProperty(ref closeToTray, value))
                return;

            ScheduleSettingsSave();
        }
    }

    public bool HasShownCloseToTrayNotice
    {
        get => hasShownCloseToTrayNotice;
        private set => SetProperty(ref hasShownCloseToTrayNotice, value);
    }

    public bool StartWithWindows
    {
        get => startWithWindows;
        set
        {
            if (!SetProperty(ref startWithWindows, value))
                return;

            if (!suppressSaveScheduling && startupService is not null)
            {
                try
                {
                    if (value)
                    {
                        string? exePath = Environment.ProcessPath;
                        if (!string.IsNullOrWhiteSpace(exePath))
                            startupService.Enable(exePath, StartMinimizedToTray);
                    }
                    else
                    {
                        startupService.Disable();
                    }
                }
                catch (Exception ex)
                {
                    SetStatus($"Không thể cập nhật khởi động cùng Windows: {ex.Message}", StatusSeverity.Warning);
                }
            }
        }
    }

    public bool StartMinimizedToTray
    {
        get => startMinimizedToTray;
        set
        {
            if (!SetProperty(ref startMinimizedToTray, value))
                return;

            if (!suppressSaveScheduling && startupService is not null && StartWithWindows)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                    startupService.Enable(exePath, value);
            }

            ScheduleSettingsSave();
        }
    }

    public bool EnableAnimations
    {
        get => enableAnimations;
        set
        {
            if (!SetProperty(ref enableAnimations, value))
                return;

            placementService.AnimationsEnabled = value;
            if (!suppressSaveScheduling && !isApplyingProfilePreferences)
                PersistCurrentMonitorPreferenceToProfile();
            ScheduleSettingsSave();
        }
    }

    public string HotkeyStatusMessage
    {
        get => hotkeyStatusMessage;
        private set => SetProperty(ref hotkeyStatusMessage, value);
    }

    public string QuickLayoutHotkeyDisplay => configuredHotkeys[HotkeyAction.QuickLayout].FormatDisplay();
    public string UndoHotkeyDisplay => configuredHotkeys[HotkeyAction.Undo].FormatDisplay();
    public string SnapLeftHotkeyDisplay => configuredHotkeys[HotkeyAction.SnapForegroundLeft].FormatDisplay();
    public string SnapRightHotkeyDisplay => configuredHotkeys[HotkeyAction.SnapForegroundRight].FormatDisplay();

    public void RefreshSystemThemeIfActive()
    {
        if (SelectedThemeMode != AppThemeMode.System)
            return;

        ThemeManager.ApplyTheme(Application.Current, AppThemeMode.System);
        ThemeChanged?.Invoke(this, AppThemeMode.System);
    }

    public void OnDisplayTopologyChanged()
    {
        CancelActiveOperationsForTopologyChange();
        platform.InvalidateMonitorCache();
        RefreshEnvironment();
        ResolveAndApplyDisplayProfile(emitNotification: true);
        SetStatus("Phát hiện thay đổi cấu hình màn hình; đã làm mới hồ sơ và danh sách màn hình.", StatusSeverity.Info);
    }

    public void NotifyDisplayEnvironmentEvent(string reason)
    {
        displayChangeCoordinator.NotifyDisplayEvent(reason);
    }

    internal DisplayProfileManager DisplayProfileManager => profileManager;
    internal DisplayChangeCoordinator DisplayChangeCoordinator => displayChangeCoordinator;

    private void CancelActiveOperationsForTopologyChange()
    {
        try
        {
            activePlacementCts?.Cancel();
        }
        catch
        {
            // Ignore cancellation race.
        }
        dragMoveMonitorService?.NotifyDisplayTopologyChanged();
    }

    private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            NotifyDisplayEnvironmentEvent("PowerResume");
    }

    private void OnSettledTopologyChanged(DisplayTopologySnapshot snapshot)
    {
        void ApplyOnUi()
        {
            RefreshEnvironment();
            ResolveAndApplyDisplayProfile(emitNotification: true, precomputedTopology: snapshot);
            ScheduleSettingsSave();
        }

        Dispatcher? d = Application.Current?.Dispatcher;
        if (d is not null && !d.CheckAccess())
            d.BeginInvoke((Action)ApplyOnUi);
        else
            ApplyOnUi();
    }

    private void ResolveAndApplyDisplayProfile(bool emitNotification, DisplayTopologySnapshot? precomputedTopology = null)
    {
        IReadOnlyList<MonitorInfo> monitors = precomputedTopology?.ActiveMonitors
            ?? Monitors.Select(m => m.Monitor).ToArray();
        DisplayTopologySnapshot topology = precomputedTopology ?? DisplayTopologyDetector.Detect(monitors);

        UpdateTopologySummary(topology);
        ProfileResolutionResult res = profileManager.ResolveForTopology(
            topology,
            BuildSettingsSnapshot(),
            Layouts.Select(l => l.Definition).ToArray());

        SyncProfileListToUi(res.Profile);

        if (SelectedMonitor is not null)
            ApplyMonitorPreferenceToUi(res.Profile, SelectedMonitor.Monitor);

        if (emitNotification && res.ProfileChanged && NotifyOnDisplayProfileChange)
        {
            DisplayProfileNotificationRequested?.Invoke(
                this,
                ("SnapSpace — Đã chuyển hồ sơ màn hình", $"Hồ sơ: {res.Profile.Name} ({topology.DisplayName})"));
        }
    }

    private void UpdateTopologySummary(DisplayTopologySnapshot topology)
    {
        var tags = new List<string> { topology.DisplayName, $"{topology.ActiveMonitors.Count} màn hình" };
        if (topology.HasMixedDpi)
            tags.Add("Mixed DPI");
        if (topology.HasMixedRefreshRate)
            tags.Add("Mixed Hz");
        ActiveTopologySummary = string.Join(" · ", tags);
    }

    private void SyncProfileListToUi(DisplayProfile activeProfile)
    {
        isApplyingProfilePreferences = true;
        try
        {
            DisplayProfiles.Clear();
            foreach (DisplayProfile p in profileManager.Profiles)
                DisplayProfiles.Add(new DisplayProfileItemViewModel(p.Id, p.Name, p.TopologyKind));

            selectedDisplayProfile = DisplayProfiles.FirstOrDefault(p =>
                string.Equals(p.Id, activeProfile.Id, StringComparison.OrdinalIgnoreCase));
            OnPropertyChanged(nameof(SelectedDisplayProfile));
            ActiveProfileModeBadge = AutoSwitchDisplayProfiles ? "Tự động" : "Thủ công";
        }
        finally
        {
            isApplyingProfilePreferences = false;
        }
    }

    private void ApplyMonitorPreferenceToUi(DisplayProfile profile, MonitorInfo monitor)
    {
        MonitorProfilePreference pref = profileManager.GetMonitorPreference(
            profile,
            monitor,
            Layouts.Select(l => l.Definition).ToArray());

        isApplyingProfilePreferences = true;
        try
        {
            OuterGapDip = pref.OuterGapDip;
            InnerGapDip = pref.InnerGapDip;
            EnableAnimations = pref.EnableAnimations;

            LayoutPresetItemViewModel? match = Layouts.FirstOrDefault(l =>
                string.Equals(l.Id, pref.LayoutId, StringComparison.OrdinalIgnoreCase))
                ?? Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id)
                ?? Layouts.FirstOrDefault();

            if (match is not null && !ReferenceEquals(match, SelectedLayout))
            {
                selectedLayout = match;
                OnPropertyChanged(nameof(SelectedLayout));
                RebuildZoneAssignments();
            }

            RecomputeAllPreviews();
            OnPropertyChanged(nameof(OuterGapPx));
            OnPropertyChanged(nameof(InnerGapPx));
            RaiseCommandStates();
        }
        finally
        {
            isApplyingProfilePreferences = false;
        }
    }

    private void PersistCurrentMonitorPreferenceToProfile()
    {
        if (profileManager.ActiveProfile is not DisplayProfile activeProfile || SelectedMonitor is null)
            return;

        profileManager.UpdateMonitorPreference(
            activeProfile,
            SelectedMonitor.Monitor,
            SelectedLayout?.Id ?? BuiltInLayouts.Default.Id,
            OuterGapDip,
            InnerGapDip,
            EnableAnimations,
            150);
    }

    public HotkeyRegistrationResult UpdateHotkey(HotkeyAction action, HotkeyGesture gesture)
    {
        (bool isValid, string? error) = gesture.Validate();
        if (!isValid)
        {
            var invalidRes = new HotkeyRegistrationResult(action, gesture, false, false, error ?? "Phím tắt không hợp lệ.");
            HotkeyStatusMessage = invalidRes.Message;
            SetStatus(invalidRes.Message, StatusSeverity.Warning);
            return invalidRes;
        }

        foreach ((HotkeyAction otherAction, HotkeyGesture otherGesture) in configuredHotkeys)
        {
            if (otherAction != action
                && otherGesture.BaseModifiers == gesture.BaseModifiers
                && otherGesture.VirtualKey == gesture.VirtualKey)
            {
                var dupRes = new HotkeyRegistrationResult(
                    action,
                    gesture,
                    false,
                    true,
                    $"Phím tắt {gesture.FormatDisplay()} bị trùng với thao tác {otherAction}.");
                HotkeyStatusMessage = dupRes.Message;
                SetStatus(dupRes.Message, StatusSeverity.Warning);
                return dupRes;
            }
        }

        if (hostWindowHandle != IntPtr.Zero && EnableGlobalHotkeys)
        {
            HotkeyRegistrationResult regResult = hotkeyService.UpdateHotkey(action, gesture);
            if (!regResult.Succeeded)
            {
                HotkeyStatusMessage = regResult.Message;
                SetStatus(regResult.Message, StatusSeverity.Warning);
                return regResult;
            }
        }

        configuredHotkeys[action] = gesture;
        RaiseHotkeyDisplayProperties();
        HotkeyStatusMessage = $"Đã cập nhật phím tắt: {gesture.FormatDisplay()}.";
        ScheduleSettingsSave();
        return new HotkeyRegistrationResult(action, gesture, true, false, HotkeyStatusMessage);
    }

    public void ResetHotkeysToDefaults()
    {
        configuredHotkeys.Clear();
        foreach ((HotkeyAction action, HotkeyGesture gesture) in HotkeyDefaults.All)
            configuredHotkeys[action] = gesture;

        RaiseHotkeyDisplayProperties();
        ApplyHotkeyState();
        ScheduleSettingsSave();
    }

    private void CompleteStartupConsent(bool enableStartup)
    {
        hasCompletedStartupConsent = true;
        if (enableStartup)
            StartWithWindows = true;
        OnPropertyChanged(nameof(ShowStartupConsentPrompt));
        ScheduleSettingsSave();
    }

    private void RaiseHotkeyDisplayProperties()
    {
        OnPropertyChanged(nameof(QuickLayoutHotkeyDisplay));
        OnPropertyChanged(nameof(UndoHotkeyDisplay));
        OnPropertyChanged(nameof(SnapLeftHotkeyDisplay));
        OnPropertyChanged(nameof(SnapRightHotkeyDisplay));
    }

    public AppThemeMode SelectedThemeMode
    {
        get => selectedThemeMode;
        set
        {
            if (!SetProperty(ref selectedThemeMode, value))
                return;

            ThemeManager.ApplyTheme(Application.Current, value);
            ThemeChanged?.Invoke(this, value);
            ScheduleSettingsSave();
        }
    }

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (!SetProperty(ref isBusy, value))
                return;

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

    public bool CanApply =>
        !IsBusy
        && SelectedMonitor is not null
        && SelectedLayout is not null
        && !HasLayoutValidationError
        && ZoneAssignments.Any(z => z.SelectedWindow?.Identity is not null);

    public bool CanUndo => !IsBusy && placementService.CanUndo;

    public void RefreshEnvironment()
    {
        string? previousMonitorId = SelectedMonitor?.Monitor.Id;
        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();

        Monitors.Clear();
        foreach (MonitorInfo monitor in monitors)
            Monitors.Add(MonitorOptionItem.FromMonitor(monitor));

        MonitorOptionItem? match = Monitors.FirstOrDefault(m =>
            string.Equals(m.Monitor.Id, previousMonitorId, StringComparison.OrdinalIgnoreCase))
            ?? Monitors.FirstOrDefault(m => m.Monitor.IsPrimary)
            ?? Monitors.FirstOrDefault();

        selectedMonitor = match;
        OnPropertyChanged(nameof(SelectedMonitor));
        OnPropertyChanged(nameof(OuterGapPx));
        OnPropertyChanged(nameof(InnerGapPx));

        RefreshWindows();
        RebuildZoneAssignments();
        RecomputeAllPreviews();
        RaiseCommandStates();
    }

    public void RefreshWindows()
    {
        var previousHandles = ZoneAssignments
            .Where(z => z.SelectedWindow?.Identity is not null)
            .ToDictionary(z => z.ZoneIndex, z => z.SelectedWindow!.Identity!.Value.Handle);

        IReadOnlyList<WindowCandidate> candidates = discoveryService.GetEligibleWindows(
            new WindowDiscoveryOptions(IncludeMaximized: AllowRestoreMaximized));

        WindowOptions.Clear();
        WindowOptions.Add(WindowOptionItem.Empty);

        foreach (WindowCandidate candidate in candidates)
        {
            string title = string.IsNullOrWhiteSpace(candidate.Title)
                ? $"({candidate.ClassName})"
                : candidate.Title;
            if (candidate.VisualState == WindowVisualState.Maximized)
                title = $"[Phóng to] {title}";

            WindowOptions.Add(new WindowOptionItem(candidate.Identity, title));
        }

        OnPropertyChanged(nameof(EligibleWindowCount));
        OnPropertyChanged(nameof(HasEligibleWindows));

        foreach (ZoneAssignmentItemViewModel zone in ZoneAssignments)
        {
            if (previousHandles.TryGetValue(zone.ZoneIndex, out long handle))
            {
                WindowOptionItem found = WindowOptions.FirstOrDefault(w => w.Identity?.Handle == handle)
                    ?? WindowOptionItem.Empty;
                zone.SetSelectedWindowSilently(found);
            }
            else if (zone.SelectedWindow is null)
            {
                zone.SetSelectedWindowSilently(WindowOptionItem.Empty);
            }
        }

        if (!HasEligibleWindows && StatusSeverity == StatusSeverity.Info)
            SetStatus("Hiện chưa phát hiện cửa sổ nào đủ điều kiện sắp xếp.", StatusSeverity.Info);

        UpdateZoneLabels();
        RaiseCommandStates();
    }

    public void AutoAssignWindows()
    {
        IReadOnlyList<WindowOptionItem> available = WindowOptions
            .Where(w => w.Identity is not null)
            .ToArray();

        for (int i = 0; i < ZoneAssignments.Count; i++)
        {
            WindowOptionItem next = i < available.Count ? available[i] : WindowOptionItem.Empty;
            ZoneAssignments[i].SetSelectedWindowSilently(next);
        }

        UpdateZoneLabels();
        RaiseCommandStates();

        if (available.Count > ZoneAssignments.Count)
        {
            SetStatus(
                $"Đã gán {ZoneAssignments.Count} cửa sổ đầu tiên; còn {available.Count - ZoneAssignments.Count} cửa sổ chưa gán.",
                StatusSeverity.Info);
        }
        else if (available.Count > 0)
        {
            SetStatus($"Đã tự động gán {available.Count} cửa sổ vào bố cục.", StatusSeverity.Info);
        }
    }

    public void ResetGaps()
    {
        OuterGapDip = LayoutDefaults.OuterGapDip;
        InnerGapDip = LayoutDefaults.InnerGapDip;
    }

    public void ClearStatus()
    {
        SetStatus("Sẵn sàng.", StatusSeverity.Info);
    }

    public void ApplyLoadedSettings(SettingsLoadResult loadResult)
    {
        ArgumentNullException.ThrowIfNull(loadResult);
        isSettingsWriteProtected = loadResult.IsWriteProtectedForNewerSchema;
        AppSettings s = loadResult.Settings;

        suppressSaveScheduling = true;
        try
        {
            // Restore built-ins first, then append valid custom presets.
            Layouts.Clear();
            foreach (LayoutDefinition builtIn in BuiltInLayouts.All)
                Layouts.Add(new LayoutPresetItemViewModel(builtIn));

            (IReadOnlyList<LayoutDefinition> customPresets, IReadOnlyList<string> presetWarnings) =
                LayoutPresetManager.LoadCustomPresets(s.CustomLayouts);
            foreach (LayoutDefinition custom in customPresets)
                Layouts.Add(new LayoutPresetItemViewModel(custom));

            preferredLayoutByMonitor.Clear();
            foreach ((string monId, string layId) in s.PreferredLayoutByMonitor)
                preferredLayoutByMonitor[monId] = layId;

            if (Enum.TryParse<AppThemeMode>(s.ThemeMode, true, out AppThemeMode theme))
                SelectedThemeMode = theme;

            OuterGapDip = s.OuterGapDip;
            InnerGapDip = s.InnerGapDip;

            string initialLayoutId = SelectedMonitor is not null
                ? LayoutPresetManager.ResolvePreferredLayoutId(
                    SelectedMonitor.Monitor.Id,
                    preferredLayoutByMonitor,
                    Layouts.Select(l => l.Definition).ToArray(),
                    s.SelectedLayoutId)
                : s.SelectedLayoutId;

            LayoutPresetItemViewModel? layoutMatch = Layouts.FirstOrDefault(l =>
                string.Equals(l.Id, initialLayoutId, StringComparison.OrdinalIgnoreCase))
                ?? Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id)
                ?? Layouts[0];
            SelectedLayout = layoutMatch;

            AllowRestoreMaximized = s.AllowRestoreMaximized;
            CloseToTray = s.CloseToTray;
            HasShownCloseToTrayNotice = s.HasShownCloseToTrayNotice;
            hasCompletedStartupConsent = s.HasCompletedStartupConsent;
            StartMinimizedToTray = s.StartMinimizedToTray;
            EnableAnimations = s.EnableAnimations;
            EnableGlobalHotkeys = s.EnableGlobalHotkeys;
            EnableShiftDragOverlay = s.EnableShiftDragOverlay;
            AutoSwitchDisplayProfiles = s.AutoSwitchDisplayProfiles;
            NotifyOnDisplayProfileChange = s.NotifyOnDisplayProfileChange;
            profileManager.LoadFromSettings(s);

            configuredHotkeys.Clear();
            foreach ((HotkeyAction action, HotkeyGesture defGesture) in HotkeyDefaults.All)
            {
                if (loadResult.Status != SettingsLoadStatus.FallbackToDefaults
                    && s.Hotkeys.TryGetValue(action.ToString(), out HotkeyGestureDto? dto))
                {
                    HotkeyGesture candidate = dto.ToGesture();
                    configuredHotkeys[action] = candidate.Validate().IsValid ? candidate : defGesture;
                }
                else
                {
                    configuredHotkeys[action] = defGesture;
                }
            }
            RaiseHotkeyDisplayProperties();
            OnPropertyChanged(nameof(ShowStartupConsentPrompt));

            if (presetWarnings.Count > 0 && string.IsNullOrWhiteSpace(loadResult.WarningMessage))
                SetStatus($"Một số bố cục tùy chỉnh bị lỗi đã được bỏ qua ({presetWarnings.Count}).", StatusSeverity.Warning);
        }
        finally
        {
            suppressSaveScheduling = false;
        }

        ResolveAndApplyDisplayProfile(emitNotification: false);
        RecomputeAllPreviews();
        RaiseCommandStates();

        if (!string.IsNullOrWhiteSpace(loadResult.WarningMessage))
            SetStatus(loadResult.WarningMessage, StatusSeverity.Warning);
    }

    public void MarkCloseToTrayNoticeShown()
    {
        if (HasShownCloseToTrayNotice)
            return;

        HasShownCloseToTrayNotice = true;
        ScheduleSettingsSave();
    }

    public async Task SaveSettingsNowAsync()
    {
        if (settingsStore is null || isSettingsWriteProtected)
            return;

        saveDebounceTimer?.Stop();
        AppSettings snapshot = BuildSettingsSnapshot();
        SettingsSaveResult saveResult = await settingsStore.SaveAsync(snapshot).ConfigureAwait(false);
        if (!saveResult.Succeeded && !string.IsNullOrWhiteSpace(saveResult.ErrorMessage))
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
                SetStatus(saveResult.ErrorMessage, StatusSeverity.Warning));
        }
    }

    private AppSettings BuildSettingsSnapshot() =>
        new()
        {
            SchemaVersion = AppSettings.CurrentSchemaVersion,
            ThemeMode = SelectedThemeMode.ToString(),
            OuterGapDip = OuterGapDip,
            InnerGapDip = InnerGapDip,
            SelectedLayoutId = SelectedLayout?.Id ?? BuiltInLayouts.Default.Id,
            AllowRestoreMaximized = AllowRestoreMaximized,
            CloseToTray = CloseToTray,
            HasShownCloseToTrayNotice = HasShownCloseToTrayNotice,
            HasCompletedStartupConsent = hasCompletedStartupConsent,
            StartMinimizedToTray = StartMinimizedToTray,
            EnableAnimations = EnableAnimations,
            AnimationDurationMs = 150,
            EnableGlobalHotkeys = EnableGlobalHotkeys,
            EnableShiftDragOverlay = EnableShiftDragOverlay,
            AutoSwitchDisplayProfiles = AutoSwitchDisplayProfiles,
            NotifyOnDisplayProfileChange = NotifyOnDisplayProfileChange,
            ManualDisplayProfileId = profileManager.ManualProfileId,
            LastActiveDisplayProfileId = profileManager.ActiveProfileId,
            DisplayProfiles = profileManager.ExportToDtos(),
            Hotkeys = configuredHotkeys.ToDictionary(
                kvp => kvp.Key.ToString(),
                kvp => HotkeyGestureDto.FromGesture(kvp.Value),
                StringComparer.OrdinalIgnoreCase),
            PreferredLayoutByMonitor = new Dictionary<string, string>(preferredLayoutByMonitor, StringComparer.OrdinalIgnoreCase),
            CustomLayouts = Layouts
                .Where(l => !l.Definition.IsBuiltIn)
                .Select(l => LayoutPresetManager.ToDto(l.Definition))
                .ToList()
        };

    public void AddOrUpdateCustomLayout(LayoutDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsBuiltIn)
            throw new InvalidOperationException("Cannot overwrite a built-in layout.");

        int existingIdx = -1;
        for (int i = 0; i < Layouts.Count; i++)
        {
            if (string.Equals(Layouts[i].Id, definition.Id, StringComparison.OrdinalIgnoreCase))
            {
                existingIdx = i;
                break;
            }
        }

        var item = new LayoutPresetItemViewModel(definition);
        if (existingIdx >= 0)
            Layouts[existingIdx] = item;
        else
            Layouts.Add(item);

        SelectedLayout = item;
        RecomputeAllPreviews();
        ScheduleSettingsSave();
        SetStatus($"Đã lưu bố cục tùy chỉnh \"{definition.Name}\".", StatusSeverity.Success);
    }

    public void DuplicateSelectedLayout()
    {
        if (SelectedLayout is null)
            return;

        LayoutDefinition copy = LayoutPresetManager.Duplicate(
            SelectedLayout.Definition,
            Layouts.Select(l => l.Definition));
        AddOrUpdateCustomLayout(copy);
    }

    public bool DeleteSelectedCustomLayout()
    {
        if (SelectedLayout is null || SelectedLayout.Definition.IsBuiltIn)
            return false;

        string removedId = SelectedLayout.Id;
        string removedName = SelectedLayout.Name;
        Layouts.Remove(SelectedLayout);

        foreach (string key in preferredLayoutByMonitor
            .Where(kvp => string.Equals(kvp.Value, removedId, StringComparison.OrdinalIgnoreCase))
            .Select(kvp => kvp.Key)
            .ToArray())
        {
            preferredLayoutByMonitor.Remove(key);
        }

        SelectedLayout = Layouts.FirstOrDefault(l => l.Id == BuiltInLayouts.Default.Id) ?? Layouts[0];
        RecomputeAllPreviews();
        ScheduleSettingsSave();
        SetStatus($"Đã xóa bố cục \"{removedName}\".", StatusSeverity.Info);
        return true;
    }

    private void OpenCreateCustomLayoutDialog()
    {
        if (SelectedMonitor is null)
            return;

        var dialog = new CustomLayoutEditorWindow(
            SelectedMonitor.Monitor,
            new GapSettings(OuterGapDip, InnerGapDip),
            SelectedThemeMode)
        {
            Owner = Application.Current?.MainWindow
        };

        if (dialog.ShowDialog() == true && dialog.ResultDefinition is not null)
            AddOrUpdateCustomLayout(dialog.ResultDefinition);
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
            AddOrUpdateCustomLayout(dialog.ResultDefinition);
    }

    private void ConfirmAndDeleteSelectedCustomLayout()
    {
        if (SelectedLayout is null || SelectedLayout.Definition.IsBuiltIn)
            return;

        MessageBoxResult confirm = MessageBox.Show(
            $"Bạn có chắc muốn xóa bố cục tùy chỉnh \"{SelectedLayout.Name}\"?",
            "Xác nhận xóa bố cục",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm == MessageBoxResult.Yes)
            DeleteSelectedCustomLayout();
    }

    private void ScheduleSettingsSave()
    {
        if (suppressSaveScheduling || settingsStore is null || isSettingsWriteProtected)
            return;

        if (saveDebounceTimer is not null)
        {
            saveDebounceTimer.Stop();
            saveDebounceTimer.Start();
        }
    }

    public void InitializeInteraction(IntPtr windowHandle)
    {
        hostWindowHandle = windowHandle;
        ApplyHotkeyState();
        ApplyDragMonitorState();
    }

    public bool HandleWindowMessage(int msg, IntPtr wParam)
    {
        if (msg == 0x0312) // WM_HOTKEY
            return hotkeyService.HandleHotkeyMessage(wParam.ToInt32());

        return false;
    }

    public void DisposeInteraction()
    {
        SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
        displayChangeCoordinator.Dispose();

        systemThemeSubscription?.Dispose();
        systemThemeSubscription = null;

        hotkeyService.HotkeyPressed -= OnHotkeyPressed;
        hotkeyService.Dispose();

        dragMoveMonitorService?.Dispose();
        dragMoveMonitorService = null;

        zoneOverlayWindow?.Close();
        zoneOverlayWindow = null;

        quickLayoutWindow?.Close();
        quickLayoutWindow = null;
    }

    public void OpenQuickLayoutPopup()
    {
        long fg = platform.GetForegroundWindowHandle();
        RefreshEnvironment();
        RecomputeAllPreviews();

        MonitorInfo? fgMonitor = fg != 0 ? platform.GetMonitorForWindow(fg) : null;
        MonitorOptionItem? initialMonitor = fgMonitor is not null
            ? Monitors.FirstOrDefault(m => string.Equals(m.Monitor.Id, fgMonitor.Id, StringComparison.OrdinalIgnoreCase))
            : SelectedMonitor;

        bool fgEligible = fg != 0 && WindowOptions.Any(w => w.Identity?.Handle == fg);

        quickLayoutWindow ??= new QuickLayoutWindow();
        quickLayoutWindow.OpenForSelection(
            fg,
            Monitors,
            initialMonitor,
            Layouts,
            SelectedLayout,
            WindowOptions,
            fgEligible,
            (monitor, layout, assignments) => QuickApplyLayoutAsync(monitor, layout, assignments),
            UndoAsync);
    }

    private void ApplyHotkeyState()
    {
        if (hostWindowHandle == IntPtr.Zero)
            return;

        if (!EnableGlobalHotkeys)
        {
            hotkeyService.UnregisterAll();
            HotkeyStatusMessage = "Phím tắt toàn cục đang tắt.";
            return;
        }

        IReadOnlyList<HotkeyRegistrationResult> results = hotkeyService.RegisterAll(
            hostWindowHandle.ToInt64(),
            configuredHotkeys);

        HotkeyRegistrationResult[] conflicts = results.Where(r => !r.Succeeded).ToArray();
        HotkeyStatusMessage = conflicts.Length == 0
            ? $"Đã kích hoạt phím tắt: {QuickLayoutHotkeyDisplay}, {UndoHotkeyDisplay}, {SnapLeftHotkeyDisplay}, {SnapRightHotkeyDisplay}."
            : $"Một số phím tắt bị xung đột: {string.Join("; ", conflicts.Select(c => c.Message))}";
    }

    private void ApplyDragMonitorState()
    {
        if (hostWindowHandle == IntPtr.Zero)
            return;

        if (!EnableShiftDragOverlay)
        {
            dragMoveMonitorService?.Stop();
            zoneOverlayWindow?.HideOverlay();
            return;
        }

        dragMoveMonitorService ??= new DragMoveMonitorService(
            platform,
            discoveryService,
            placementService,
            () => (SelectedLayout?.Definition ?? BuiltInLayouts.Default, new GapSettings(OuterGapDip, InnerGapDip)),
            OnDragOverlayUpdated);

        if (!dragMoveMonitorService.IsRunning)
            _ = dragMoveMonitorService.Start();
    }

    private void OnDragOverlayUpdated(DragOverlayUpdate update)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
            return;

        if (dispatcher.CheckAccess())
        {
            ApplyDragOverlayUpdate(update);
            return;
        }

        dispatcher.BeginInvoke(DispatcherPriority.Send, () => ApplyDragOverlayUpdate(update));
    }

    private void ApplyDragOverlayUpdate(DragOverlayUpdate update)
    {
        if (update.SequenceId < Volatile.Read(ref lastAppliedOverlaySequence))
            return;

        Volatile.Write(ref lastAppliedOverlaySequence, update.SequenceId);

        if (!update.ShowOverlay || update.Monitor is null || update.Layout is null)
        {
            zoneOverlayWindow?.HideOverlay();
            return;
        }

        zoneOverlayWindow ??= new ZoneOverlayWindow();
        zoneOverlayWindow.ShowOverlay(update.Monitor.WorkArea, update.Layout, update.HoveredZoneIndex);
    }

    private async void OnHotkeyPressed(object? sender, HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.QuickLayout:
                OpenQuickLayoutPopup();
                break;

            case HotkeyAction.Undo:
                await UndoAsync();
                break;

            case HotkeyAction.SnapForegroundLeft:
                await SnapForegroundAsync(snapRight: false);
                break;

            case HotkeyAction.SnapForegroundRight:
                await SnapForegroundAsync(snapRight: true);
                break;
        }
    }

    private async Task SnapForegroundAsync(bool snapRight)
    {
        long fg = platform.GetForegroundWindowHandle();
        LayoutDefinition layout = SelectedLayout?.Definition ?? BuiltInLayouts.Default;
        var gaps = new GapSettings(OuterGapDip, InnerGapDip);
        ForegroundSnapResult res = await foregroundSnapService.SnapForegroundAsync(
            fg,
            layout,
            gaps,
            snapRight,
            AllowRestoreMaximized);

        SetStatus(res.Message, res.Succeeded ? StatusSeverity.Success : StatusSeverity.Warning);
        RefreshWindows();
        RaiseCommandStates();
    }

    internal async Task<LayoutApplicationResult?> QuickApplyLayoutAsync(
        MonitorInfo targetMonitor,
        LayoutDefinition layout,
        IReadOnlyList<ZoneWindowAssignment> assignments)
    {
        ArgumentNullException.ThrowIfNull(targetMonitor);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(assignments);

        SelectedMonitor = Monitors.FirstOrDefault(m =>
            string.Equals(m.Monitor.Id, targetMonitor.Id, StringComparison.OrdinalIgnoreCase)) ?? SelectedMonitor;
        SelectedLayout = Layouts.FirstOrDefault(l => l.Id == layout.Id) ?? SelectedLayout;

        if (assignments.Count == 0)
        {
            SetStatus("Quick Layout: Không có cửa sổ nào được chọn; không di chuyển cửa sổ nào.", StatusSeverity.Warning);
            return null;
        }

        IsBusy = true;
        var cts = new CancellationTokenSource();
        activePlacementCts?.Dispose();
        activePlacementCts = cts;
        try
        {
            var gaps = new GapSettings(OuterGapDip, InnerGapDip);
            LayoutApplicationResult result = await layoutApplicationService.ApplyLayoutAsync(
                targetMonitor,
                layout,
                gaps,
                assignments,
                allowRestoreMaximized: AllowRestoreMaximized,
                cancellationToken: cts.Token,
                enableAnimationOverride: EnableAnimations);

            if (!result.ValidationSucceeded || result.PlacementResult is null)
            {
                SetStatus(result.ErrorMessage ?? "Quick Layout: Không thể áp dụng bố cục.", StatusSeverity.Error);
                return result;
            }

            int okCount = result.PlacementResult.Outcomes.Count(o =>
                o.Status is PlacementStatus.ExactSuccess or PlacementStatus.PartialOrDegraded);
            SetStatus(
                okCount > 0
                    ? $"Quick Layout ({layout.Name}): Đã sắp xếp {okCount}/{assignments.Count} cửa sổ."
                    : "Quick Layout: Không có cửa sổ nào được đặt thành công.",
                okCount == assignments.Count ? StatusSeverity.Success : StatusSeverity.Warning);
            return result;
        }
        finally
        {
            IsBusy = false;
            RefreshWindows();
            RaiseCommandStates();
        }
    }

    internal async Task<ForegroundSnapResult> QuickSnapForegroundAsync(LayoutDefinition layout, long foregroundHandle)
    {
        var gaps = new GapSettings(OuterGapDip, InnerGapDip);
        ForegroundSnapResult snap = await foregroundSnapService.SnapForegroundAsync(
            foregroundHandle,
            layout,
            gaps,
            snapRight: false,
            AllowRestoreMaximized);

        SetStatus(snap.Message, snap.Succeeded ? StatusSeverity.Success : StatusSeverity.Warning);
        RefreshWindows();
        RaiseCommandStates();
        return snap;
    }

    internal async Task ApplyAsync()
    {
        if (!CanApply || SelectedMonitor is null || SelectedLayout is null)
            return;

        var assignments = ZoneAssignments
            .Where(z => z.SelectedWindow?.Identity is not null)
            .Select(z => new ZoneWindowAssignment(z.ZoneIndex, z.SelectedWindow!.Identity!.Value))
            .ToArray();

        if (assignments.Length == 0)
        {
            SetStatus("Vui lòng chọn ít nhất một cửa sổ trước khi áp dụng.", StatusSeverity.Warning);
            return;
        }

        IsBusy = true;
        var cts = new CancellationTokenSource();
        activePlacementCts?.Dispose();
        activePlacementCts = cts;
        try
        {
            var gaps = new GapSettings(OuterGapDip, InnerGapDip);
            LayoutApplicationResult result = await layoutApplicationService.ApplyLayoutAsync(
                SelectedMonitor.Monitor,
                SelectedLayout.Definition,
                gaps,
                assignments,
                allowRestoreMaximized: AllowRestoreMaximized,
                cancellationToken: cts.Token,
                enableAnimationOverride: EnableAnimations);

            if (!result.ValidationSucceeded || result.PlacementResult is null)
            {
                SetStatus(result.ErrorMessage ?? "Không thể áp dụng bố cục.", StatusSeverity.Error);
                return;
            }

            BatchPlacementResult batch = result.PlacementResult;
            int exactCount = batch.Outcomes.Count(o => o.Status == PlacementStatus.ExactSuccess);
            int partialCount = batch.Outcomes.Count(o => o.Status == PlacementStatus.PartialOrDegraded);
            int skippedOrFailed = batch.Outcomes.Count - exactCount - partialCount;

            if (skippedOrFailed == 0 && partialCount == 0)
            {
                SetStatus($"Đã sắp xếp thành công {exactCount} cửa sổ theo bố cục {SelectedLayout.Name}.", StatusSeverity.Success);
            }
            else if (exactCount + partialCount > 0)
            {
                string detail = batch.Outcomes
                    .Where(o => o.Status is PlacementStatus.Skipped or PlacementStatus.Failed or PlacementStatus.PartialOrDegraded)
                    .Select(o => o.ReasonCode.ToString())
                    .Distinct()
                    .Aggregate((a, b) => $"{a}, {b}");
                SetStatus(
                    $"Áp dụng hoàn tất một phần: {exactCount} chính xác, {partialCount} giới hạn, {skippedOrFailed} bỏ qua/lỗi ({detail}).",
                    StatusSeverity.Warning);
            }
            else
            {
                SetStatus("Không có cửa sổ nào được đặt thành công (cửa sổ có thể đã đóng hoặc bị từ chối quyền).", StatusSeverity.Error);
            }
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
        if (!CanUndo)
            return;

        IsBusy = true;
        try
        {
            UndoTransactionResult? undo = await placementService.UndoLastAsync();
            if (undo is null)
            {
                SetStatus("Không có thao tác nào để hoàn tác.", StatusSeverity.Info);
                return;
            }

            int okCount = undo.Outcomes.Count(o => o.Status == PlacementStatus.ExactSuccess);
            int total = undo.Outcomes.Count;
            if (okCount == total)
            {
                SetStatus($"Đã hoàn tác vị trí của {okCount} cửa sổ.", StatusSeverity.Success);
            }
            else
            {
                SetStatus($"Hoàn tác một phần: {okCount}/{total} cửa sổ được khôi phục.", StatusSeverity.Warning);
            }
        }
        finally
        {
            IsBusy = false;
            RefreshWindows();
            RaiseCommandStates();
        }
    }

    private void RebuildZoneAssignments()
    {
        var previousByZone = ZoneAssignments.ToDictionary(z => z.ZoneIndex, z => z.SelectedWindow);
        ZoneAssignments.Clear();

        if (SelectedLayout is null)
            return;

        for (int i = 0; i < SelectedLayout.ZoneCount; i++)
        {
            var item = new ZoneAssignmentItemViewModel(i, OnZoneWindowSelectionChanged);
            WindowOptionItem initial = previousByZone.TryGetValue(i, out WindowOptionItem? prev) && prev is not null
                ? prev
                : WindowOptionItem.Empty;
            item.SetSelectedWindowSilently(initial);
            ZoneAssignments.Add(item);
        }

        UpdateZoneLabels();
    }

    private void OnZoneWindowSelectionChanged(ZoneAssignmentItemViewModel changedZone, WindowOptionItem? selected)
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
        var labels = new Dictionary<int, string>();
        foreach (ZoneAssignmentItemViewModel zone in ZoneAssignments)
        {
            if (zone.SelectedWindow?.Identity is not null)
                labels[zone.ZoneIndex] = zone.SelectedWindow.DisplayName;
        }

        ZoneLabels = labels;
    }

    private void RecomputeAllPreviews()
    {
        MonitorInfo? monitor = SelectedMonitor?.Monitor;
        var gaps = new GapSettings(OuterGapDip, InnerGapDip);

        foreach (LayoutPresetItemViewModel preset in Layouts)
        {
            if (monitor is null)
            {
                preset.PreviewLayout = null;
                continue;
            }

            LayoutComputationResult res = LayoutEngine.Compute(preset.Definition, gaps, monitor.WorkArea, monitor.Dpi);
            preset.PreviewLayout = res.IsSuccess ? res.Layout : null;
        }

        RecomputeCurrentPreview();
    }

    private void RecomputeCurrentPreview()
    {
        if (SelectedMonitor is null || SelectedLayout is null)
        {
            CurrentPreviewLayout = null;
            LayoutValidationError = "Không tìm thấy màn hình khả dụng.";
            return;
        }

        LayoutComputationResult res = LayoutEngine.Compute(
            SelectedLayout.Definition,
            new GapSettings(OuterGapDip, InnerGapDip),
            SelectedMonitor.Monitor.WorkArea,
            SelectedMonitor.Monitor.Dpi);

        if (res.IsSuccess && res.Layout is not null)
        {
            CurrentPreviewLayout = res.Layout;
            LayoutValidationError = null;
        }
        else
        {
            CurrentPreviewLayout = null;
            LayoutValidationError = res.ErrorMessage ?? "Khoảng cách quá lớn so với kích thước màn hình.";
        }
    }

    private void SetStatus(string message, StatusSeverity severity)
    {
        StatusMessage = message;
        StatusSeverity = severity;
    }

    private void RaiseCommandStates()
    {
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanEditSelectedLayout));
        OnPropertyChanged(nameof(CanDeleteSelectedLayout));
        RefreshCommand.RaiseCanExecuteChanged();
        AutoAssignCommand.RaiseCanExecuteChanged();
        ResetGapsCommand.RaiseCanExecuteChanged();
        ApplyCommand.RaiseCanExecuteChanged();
        UndoCommand.RaiseCanExecuteChanged();
        CreateCustomLayoutCommand.RaiseCanExecuteChanged();
        DuplicateLayoutCommand.RaiseCanExecuteChanged();
        EditCustomLayoutCommand.RaiseCanExecuteChanged();
        DeleteCustomLayoutCommand.RaiseCanExecuteChanged();
    }
}
