using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;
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
using SnapSpace.Windows.Integration;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;

namespace SnapSpace.App.Runtime;

/// <summary>
/// Application-scoped resident runtime and composition root.
/// Owns window engine, display profiles, hotkeys, drag overlay, settings persistence,
/// and transient interaction popups completely independent of any open MainWindow.
/// </summary>
internal sealed class SnapSpaceRuntime : IDisposable
{
    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly WindowPlacementService placementService;
    private readonly LayoutApplicationService layoutApplicationService;
    private readonly ForegroundSnapService foregroundSnapService;
    private readonly GlobalHotkeyService hotkeyService;
    private readonly SettingsStore? settingsStore;
    private readonly StartupRegistrationService? startupService;
    private readonly DisplayProfileManager profileManager = new();
    private readonly DisplayChangeCoordinator displayChangeCoordinator;
    private readonly DispatcherTimer? saveDebounceTimer;
    private readonly object stateLock = new();

    private NativeRuntimeHost? nativeHost;
    private IntPtr explicitHostHandle;
    private DragMoveMonitorService? dragMoveMonitorService;
    private ZoneOverlayWindow? zoneOverlayWindow;
    private QuickLayoutWindow? quickLayoutWindow;
    private CancellationTokenSource? activePlacementCts;
    private IDisposable? systemThemeSubscription;

    private readonly List<LayoutDefinition> layouts = new(BuiltInLayouts.All);
    private readonly Dictionary<string, string> preferredLayoutByMonitor = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<HotkeyAction, HotkeyGesture> configuredHotkeys = new(HotkeyDefaults.All);
    private IReadOnlyList<MonitorInfo> currentMonitors = Array.Empty<MonitorInfo>();
    private DisplayTopologySnapshot currentTopology = DisplayTopologyDetector.Detect(Array.Empty<MonitorInfo>());

    private AppThemeMode themeMode = AppThemeMode.Dark;
    private AppColorPalette colorPalette = AppColorPalette.BlueSteel;
    private int outerGapDip = LayoutDefaults.OuterGapDip;
    private int innerGapDip = LayoutDefaults.InnerGapDip;
    private string selectedLayoutId = BuiltInLayouts.Default.Id;
    private bool allowRestoreMaximized;
    private bool closeToTray = true;
    private bool hasShownCloseToTrayNotice;
    private bool hasCompletedStartupConsent;
    private bool startWithWindows;
    private bool startMinimizedToTray = true;
    private bool enableAnimations = true;
    private int animationDurationMs = 150;
    private bool enableGlobalHotkeys = true;
    private bool enableShiftDragOverlay = true;
    private bool autoSwitchDisplayProfiles = true;
    private bool notifyOnDisplayProfileChange;
    private bool isSettingsWriteProtected;
    private bool isDirty;
    private bool disposed;
    private long lastAppliedOverlaySequence;
    private string hotkeyStatusMessage = "Phím tắt mặc định: Ctrl+Alt+Space (Quick Layout), Ctrl+Alt+Z (Hoàn tác), Ctrl+Alt+Left/Right.";
    private string lastStatusMessage = "Sẵn sàng.";
    private StatusSeverity lastStatusSeverity = StatusSeverity.Info;

    public SnapSpaceRuntime(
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

            if (this.settingsStore is not null)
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
        }

        if (this.startupService is not null)
            startWithWindows = this.startupService.IsEnabled();

        RefreshMonitorsAndTopology(emitNotification: false);
    }

    public event EventHandler? StateChanged;
    public event EventHandler<(AppThemeMode ThemeMode, AppColorPalette Palette)>? ThemeChanged;
    public event EventHandler<(string Title, string Message)>? DisplayProfileNotificationRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler<(string Message, StatusSeverity Severity)>? StatusChanged;

    public IWindowPlatform Platform => platform;
    public WindowDiscoveryService DiscoveryService => discoveryService;
    public WindowPlacementService PlacementService => placementService;
    public LayoutApplicationService LayoutApplicationService => layoutApplicationService;
    public DisplayProfileManager ProfileManager => profileManager;

    public bool CanUndo => placementService.CanUndo;
    public bool IsNativeHostInitialized => nativeHost is not null;
    public bool HasLiveQuickLayout => quickLayoutWindow is not null;
    public bool HasLiveOverlay => zoneOverlayWindow is not null;

    public AppThemeMode ThemeMode => themeMode;
    public AppColorPalette ColorPalette => colorPalette;
    public int OuterGapDip => outerGapDip;
    public int InnerGapDip => innerGapDip;
    public string SelectedLayoutId => selectedLayoutId;
    public bool AllowRestoreMaximized => allowRestoreMaximized;
    public bool CloseToTray => closeToTray;
    public bool HasShownCloseToTrayNotice => hasShownCloseToTrayNotice;
    public bool HasCompletedStartupConsent => hasCompletedStartupConsent;
    public bool StartWithWindows => startWithWindows;
    public bool StartMinimizedToTray => startMinimizedToTray;
    public bool EnableAnimations => enableAnimations;
    public int AnimationDurationMs => animationDurationMs;
    public bool EnableGlobalHotkeys => enableGlobalHotkeys;
    public bool EnableShiftDragOverlay => enableShiftDragOverlay;
    public bool AutoSwitchDisplayProfiles => autoSwitchDisplayProfiles;
    public bool NotifyOnDisplayProfileChange => notifyOnDisplayProfileChange;
    public string HotkeyStatusMessage => hotkeyStatusMessage;
    public string LastStatusMessage => lastStatusMessage;
    public StatusSeverity LastStatusSeverity => lastStatusSeverity;

    public IReadOnlyList<MonitorInfo> CurrentMonitors
    {
        get { lock (stateLock) return currentMonitors; }
    }

    public DisplayTopologySnapshot CurrentTopology
    {
        get { lock (stateLock) return currentTopology; }
    }

    public IReadOnlyList<LayoutDefinition> GetLayoutsSnapshot()
    {
        lock (stateLock)
            return layouts.ToArray();
    }

    public IReadOnlyDictionary<HotkeyAction, HotkeyGesture> GetHotkeysSnapshot()
    {
        lock (stateLock)
            return new Dictionary<HotkeyAction, HotkeyGesture>(configuredHotkeys);
    }

    public IReadOnlyDictionary<string, string> GetPreferredLayoutByMonitorSnapshot()
    {
        lock (stateLock)
            return new Dictionary<string, string>(preferredLayoutByMonitor, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Initializes the minimal hidden native host so global hotkeys, Shift-drag overlay,
    /// and Windows display/power/theme notifications run with no MainWindow created.
    /// </summary>
    public void InitializeNativeHost()
    {
        if (disposed || nativeHost is not null)
            return;

        nativeHost = new NativeRuntimeHost
        {
            HotkeyMessageHandler = wParam => hotkeyService.HandleHotkeyMessage(wParam)
        };
        nativeHost.DisplayEnvironmentSignalReceived += NotifyDisplayEnvironmentEvent;
        nativeHost.SystemThemeSignalReceived += RefreshSystemThemeIfActive;

        ApplyHotkeyState();
        ApplyDragMonitorState();
    }

    public void InitializeInteractionForHandle(IntPtr handle)
    {
        if (handle == IntPtr.Zero || disposed)
            return;

        explicitHostHandle = handle;
        ApplyHotkeyState(handle);
        ApplyDragMonitorState();
    }

    public bool HandleWindowMessage(int msg, IntPtr wParam)
    {
        if (msg == 0x0312)
            return hotkeyService.HandleHotkeyMessage(wParam.ToInt32());
        return false;
    }

    public void NotifyDisplayEnvironmentEvent(string reason)
    {
        if (!disposed)
            displayChangeCoordinator.NotifyDisplayEvent(reason);
    }

    public DisplayTopologySnapshot FlushDisplayCoordinatorForTest() =>
        displayChangeCoordinator.FlushNowForTest();

    /// <summary>
    /// Single runtime resolver for effective placement context on any target monitor.
    /// Completely independent of UI monitor selection.
    /// </summary>
    public MonitorPlacementContext ResolveEffectiveContext(MonitorInfo targetMonitor)
    {
        ArgumentNullException.ThrowIfNull(targetMonitor);
        lock (stateLock)
        {
            LayoutDefinition[] available = layouts.ToArray();
            if (profileManager.ActiveProfile is DisplayProfile profile)
            {
                MonitorProfilePreference pref = profileManager.GetMonitorPreference(profile, targetMonitor, available);
                LayoutDefinition layout = available.FirstOrDefault(l =>
                    string.Equals(l.Id, pref.LayoutId, StringComparison.OrdinalIgnoreCase))
                    ?? available.FirstOrDefault(l => string.Equals(l.Id, BuiltInLayouts.Default.Id, StringComparison.OrdinalIgnoreCase))
                    ?? BuiltInLayouts.Default;
                return new MonitorPlacementContext(
                    layout,
                    new GapSettings(pref.OuterGapDip, pref.InnerGapDip),
                    pref.EnableAnimations,
                    pref.AnimationDurationMs);
            }

            string preferredId = LayoutPresetManager.ResolvePreferredLayoutId(
                targetMonitor.Id,
                preferredLayoutByMonitor,
                available,
                selectedLayoutId);
            LayoutDefinition fallbackLayout = available.FirstOrDefault(l =>
                string.Equals(l.Id, preferredId, StringComparison.OrdinalIgnoreCase))
                ?? BuiltInLayouts.Default;
            return new MonitorPlacementContext(
                fallbackLayout,
                new GapSettings(outerGapDip, innerGapDip),
                enableAnimations,
                animationDurationMs);
        }
    }

    public void ApplyLoadedSettings(SettingsLoadResult loadResult)
    {
        ArgumentNullException.ThrowIfNull(loadResult);
        AppSettings s = loadResult.Settings;

        lock (stateLock)
        {
            isSettingsWriteProtected = loadResult.IsWriteProtectedForNewerSchema;

            layouts.Clear();
            layouts.AddRange(BuiltInLayouts.All);
            (IReadOnlyList<LayoutDefinition> customPresets, IReadOnlyList<string> presetWarnings) =
                LayoutPresetManager.LoadCustomPresets(s.CustomLayouts);
            layouts.AddRange(customPresets);

            preferredLayoutByMonitor.Clear();
            foreach ((string monId, string layId) in s.PreferredLayoutByMonitor)
                preferredLayoutByMonitor[monId] = layId;

            if (Enum.TryParse<AppThemeMode>(s.ThemeMode, true, out AppThemeMode parsedTheme))
                themeMode = parsedTheme;

            colorPalette = string.Equals(s.ColorPalette, "CyanGraphite", StringComparison.OrdinalIgnoreCase)
                ? AppColorPalette.CyanGraphite
                : AppColorPalette.BlueSteel;

            outerGapDip = s.OuterGapDip;
            innerGapDip = s.InnerGapDip;
            selectedLayoutId = s.SelectedLayoutId;
            allowRestoreMaximized = s.AllowRestoreMaximized;
            closeToTray = s.CloseToTray;
            hasShownCloseToTrayNotice = s.HasShownCloseToTrayNotice;
            hasCompletedStartupConsent = s.HasCompletedStartupConsent;
            startMinimizedToTray = s.StartMinimizedToTray;
            enableAnimations = s.EnableAnimations;
            animationDurationMs = Math.Clamp(s.AnimationDurationMs, 120, 180);
            enableGlobalHotkeys = s.EnableGlobalHotkeys;
            enableShiftDragOverlay = s.EnableShiftDragOverlay;
            autoSwitchDisplayProfiles = s.AutoSwitchDisplayProfiles;
            notifyOnDisplayProfileChange = s.NotifyOnDisplayProfileChange;

            profileManager.LoadFromSettings(s);
            if (!autoSwitchDisplayProfiles && string.IsNullOrWhiteSpace(profileManager.ManualProfileId))
            {
                profileManager.ManualProfileId = profileManager.ActiveProfileId
                    ?? s.LastActiveDisplayProfileId
                    ?? profileManager.Profiles.FirstOrDefault()?.Id;
            }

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

            if (presetWarnings.Count > 0 && string.IsNullOrWhiteSpace(loadResult.WarningMessage))
                SetStatus($"Một số bố cục tùy chỉnh bị lỗi đã được bỏ qua ({presetWarnings.Count}).", StatusSeverity.Warning);
        }

        placementService.AnimationsEnabled = enableAnimations;
        ApplyThemeToApplication();
        RefreshMonitorsAndTopology(emitNotification: false);
        ApplyHotkeyState();
        ApplyDragMonitorState();

        if (!string.IsNullOrWhiteSpace(loadResult.WarningMessage))
            SetStatus(loadResult.WarningMessage, StatusSeverity.Warning);

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshMonitorsAndTopology(bool emitNotification)
    {
        platform.InvalidateMonitorCache();
        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
        DisplayTopologySnapshot topology = DisplayTopologyDetector.Detect(monitors);
        ApplyTopologySnapshot(topology, emitNotification);
    }

    private void ApplyTopologySnapshot(DisplayTopologySnapshot topology, bool emitNotification)
    {
        ProfileResolutionResult res;
        lock (stateLock)
        {
            currentMonitors = topology.ActiveMonitors;
            currentTopology = topology;
            res = profileManager.ResolveForTopology(
                topology,
                BuildSettingsSnapshotLocked(),
                layouts.ToArray());
        }

        if (emitNotification && res.ProfileChanged && notifyOnDisplayProfileChange)
        {
            DisplayProfileNotificationRequested?.Invoke(
                this,
                ("SnapSpace — Đã chuyển hồ sơ màn hình", $"Hồ sơ: {res.Profile.Name} ({topology.DisplayName})"));
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateTheme(AppThemeMode mode, AppColorPalette palette)
    {
        bool changed = false;
        lock (stateLock)
        {
            if (themeMode != mode || colorPalette != palette)
            {
                themeMode = mode;
                colorPalette = palette;
                changed = true;
            }
        }

        if (!changed)
            return;

        ApplyThemeToApplication();
        ScheduleSettingsSave();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshSystemThemeIfActive()
    {
        if (themeMode == AppThemeMode.System)
            ApplyThemeToApplication();
    }

    private void ApplyThemeToApplication()
    {
        ThemeManager.ApplyTheme(Application.Current, themeMode, colorPalette);
        ThemeChanged?.Invoke(this, (themeMode, colorPalette));
    }

    public void SetAutoSwitchDisplayProfiles(bool enabled)
    {
        lock (stateLock)
        {
            if (autoSwitchDisplayProfiles == enabled)
                return;

            autoSwitchDisplayProfiles = enabled;
            profileManager.AutoSwitchEnabled = enabled;
            if (enabled)
            {
                profileManager.ManualProfileId = null;
            }
            else if (string.IsNullOrWhiteSpace(profileManager.ManualProfileId))
            {
                profileManager.ManualProfileId = profileManager.ActiveProfileId
                    ?? profileManager.Profiles.FirstOrDefault()?.Id;
            }
        }

        if (enabled)
            RefreshMonitorsAndTopology(emitNotification: false);

        ScheduleSettingsSave();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public DisplayProfile? SelectManualDisplayProfile(string profileId)
    {
        DisplayProfile? selected;
        lock (stateLock)
        {
            selected = profileManager.SelectManualProfile(profileId);
            if (selected is null)
                return null;

            autoSwitchDisplayProfiles = false;
        }

        ScheduleSettingsSave();
        SetStatus($"Đã chuyển sang hồ sơ \"{selected.Name}\" (không tự ý di chuyển cửa sổ).", StatusSeverity.Info);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return selected;
    }

    public void UpdateMonitorPreference(
        MonitorInfo monitor,
        string layoutId,
        int outerDip,
        int innerDip,
        bool animationsEnabled,
        int durationMs)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        lock (stateLock)
        {
            outerGapDip = Math.Clamp(outerDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
            innerGapDip = Math.Clamp(innerDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
            selectedLayoutId = layoutId;
            enableAnimations = animationsEnabled;
            animationDurationMs = Math.Clamp(durationMs, 120, 180);
            preferredLayoutByMonitor[monitor.Id] = layoutId;

            if (profileManager.ActiveProfile is DisplayProfile activeProfile)
            {
                profileManager.UpdateMonitorPreference(
                    activeProfile,
                    monitor,
                    layoutId,
                    outerGapDip,
                    innerGapDip,
                    enableAnimations,
                    animationDurationMs);
            }
        }

        placementService.AnimationsEnabled = animationsEnabled;
        dragMoveMonitorService?.InvalidateLayoutCache();
        ScheduleSettingsSave();
    }

    public void UpdateGeneralSettings(
        bool? closeToTrayValue = null,
        bool? startMinimizedValue = null,
        bool? allowRestoreMaximizedValue = null,
        bool? enableAnimationsValue = null,
        bool? enableGlobalHotkeysValue = null,
        bool? enableShiftDragValue = null,
        bool? notifyOnProfileChangeValue = null)
    {
        bool hotkeyChanged = false;
        bool dragChanged = false;
        bool animChanged = false;

        lock (stateLock)
        {
            if (closeToTrayValue.HasValue) closeToTray = closeToTrayValue.Value;
            if (startMinimizedValue.HasValue) startMinimizedToTray = startMinimizedValue.Value;
            if (allowRestoreMaximizedValue.HasValue) allowRestoreMaximized = allowRestoreMaximizedValue.Value;
            if (notifyOnProfileChangeValue.HasValue) notifyOnDisplayProfileChange = notifyOnProfileChangeValue.Value;

            if (enableAnimationsValue.HasValue && enableAnimations != enableAnimationsValue.Value)
            {
                enableAnimations = enableAnimationsValue.Value;
                animChanged = true;
            }

            if (enableGlobalHotkeysValue.HasValue && enableGlobalHotkeys != enableGlobalHotkeysValue.Value)
            {
                enableGlobalHotkeys = enableGlobalHotkeysValue.Value;
                hotkeyChanged = true;
            }

            if (enableShiftDragValue.HasValue && enableShiftDragOverlay != enableShiftDragValue.Value)
            {
                enableShiftDragOverlay = enableShiftDragValue.Value;
                dragChanged = true;
            }
        }

        if (animChanged)
            placementService.AnimationsEnabled = enableAnimations;
        if (hotkeyChanged)
            ApplyHotkeyState();
        if (dragChanged)
            ApplyDragMonitorState();

        ScheduleSettingsSave();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool TrySetStartWithWindows(bool enabled, out string? errorMessage)
    {
        errorMessage = null;
        if (startupService is null)
        {
            startWithWindows = enabled;
            return true;
        }

        try
        {
            if (enabled)
            {
                string exePath = Environment.ProcessPath ?? string.Empty;
                startupService.Enable(exePath, startMinimizedToTray);
            }
            else
            {
                startupService.Disable();
            }
        }
        catch (Exception ex)
        {
            errorMessage = $"Không thể cập nhật thiết lập khởi động cùng Windows: {ex.Message}";
            SetStatus(errorMessage, StatusSeverity.Error);
            return false;
        }

        startWithWindows = enabled;
        hasCompletedStartupConsent = true;
        ScheduleSettingsSave();
        SetStatus(enabled ? "Đã bật khởi động cùng Windows." : "Đã tắt khởi động cùng Windows.", StatusSeverity.Info);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void CompleteStartupConsent(bool enableStartup)
    {
        hasCompletedStartupConsent = true;
        if (enableStartup)
        {
            _ = TrySetStartWithWindows(true, out _);
        }
        else
        {
            ScheduleSettingsSave();
            SetStatus("Đã ghi nhận lựa chọn không tự khởi động cùng Windows.", StatusSeverity.Info);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void MarkCloseToTrayNoticeShown()
    {
        if (hasShownCloseToTrayNotice)
            return;

        hasShownCloseToTrayNotice = true;
        ScheduleSettingsSave();
    }

    public void AddOrUpdateCustomLayout(LayoutDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsBuiltIn)
            throw new InvalidOperationException("Cannot overwrite a built-in layout.");

        lock (stateLock)
        {
            int idx = layouts.FindIndex(l => string.Equals(l.Id, definition.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                layouts[idx] = definition;
            else
                layouts.Add(definition);
        }

        dragMoveMonitorService?.InvalidateLayoutCache();
        ScheduleSettingsSave();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool RemoveCustomLayout(string layoutId)
    {
        bool removed;
        lock (stateLock)
        {
            int idx = layouts.FindIndex(l => !l.IsBuiltIn && string.Equals(l.Id, layoutId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
                return false;

            layouts.RemoveAt(idx);
            removed = true;
        }

        if (removed)
        {
            dragMoveMonitorService?.InvalidateLayoutCache();
            ScheduleSettingsSave();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public HotkeyRegistrationResult UpdateHotkey(HotkeyAction action, HotkeyGesture gesture)
    {
        (bool isValid, string? error) = gesture.Validate();
        if (!isValid)
        {
            var invalidRes = new HotkeyRegistrationResult(action, gesture, false, false, error ?? "Phím tắt không hợp lệ.");
            hotkeyStatusMessage = invalidRes.Message;
            SetStatus(invalidRes.Message, StatusSeverity.Warning);
            return invalidRes;
        }

        HotkeyGesture? previous = null;
        lock (stateLock)
        {
            foreach ((HotkeyAction otherAction, HotkeyGesture otherGesture) in configuredHotkeys)
            {
                if (otherAction != action
                    && otherGesture.BaseModifiers == gesture.BaseModifiers
                    && otherGesture.VirtualKey == gesture.VirtualKey)
                {
                    var dup = new HotkeyRegistrationResult(action, gesture, false, true, $"Phím tắt {gesture.FormatDisplay()} trùng với {otherAction}.");
                    hotkeyStatusMessage = dup.Message;
                    SetStatus(dup.Message, StatusSeverity.Warning);
                    return dup;
                }
            }

            if (configuredHotkeys.TryGetValue(action, out HotkeyGesture prev))
                previous = prev;
            configuredHotkeys[action] = gesture;
        }

        IReadOnlyList<HotkeyRegistrationResult> results = ApplyHotkeyState();
        HotkeyRegistrationResult? actionResult = results.FirstOrDefault(r => r.Action == action);
        if (actionResult is not null && !actionResult.Succeeded)
        {
            if (previous is not null)
            {
                lock (stateLock)
                    configuredHotkeys[action] = previous.Value;
                ApplyHotkeyState();
            }

            SetStatus(actionResult.Message, StatusSeverity.Warning);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return actionResult;
        }

        ScheduleSettingsSave();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return actionResult ?? new HotkeyRegistrationResult(action, gesture, true, false, $"Đã cập nhật phím tắt {gesture.FormatDisplay()}.");
    }

    public void ResetHotkeysToDefaults()
    {
        lock (stateLock)
        {
            configuredHotkeys.Clear();
            foreach ((HotkeyAction action, HotkeyGesture gesture) in HotkeyDefaults.All)
                configuredHotkeys[action] = gesture;
        }

        ApplyHotkeyState();
        ScheduleSettingsSave();
        SetStatus("Đã khôi phục phím tắt mặc định.", StatusSeverity.Info);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void OpenQuickLayoutPopup()
    {
        long fg = platform.GetForegroundWindowHandle();
        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
        DisplayTopologySnapshot topology = DisplayTopologyDetector.Detect(monitors);
        ApplyTopologySnapshot(topology, emitNotification: false);

        IReadOnlyList<WindowCandidate> discovered = discoveryService.GetEligibleWindows();
        var windowOptions = new List<WindowOptionItem>(discovered.Count + 1) { WindowOptionItem.Empty };
        windowOptions.AddRange(discovered.Select(w => new WindowOptionItem(
            w.Identity,
            string.IsNullOrWhiteSpace(w.Title) ? w.ClassName : w.Title)));

        MonitorInfo? fgMonitor = fg != 0 ? platform.GetMonitorForWindow(fg) : null;
        MonitorOptionItem[] monitorItems = monitors.Select(MonitorOptionItem.FromMonitor).ToArray();
        MonitorOptionItem? initialMonitor = fgMonitor is not null
            ? monitorItems.FirstOrDefault(m => string.Equals(m.Monitor.Id, fgMonitor.Id, StringComparison.OrdinalIgnoreCase))
            : monitorItems.FirstOrDefault();

        MonitorInfo? contextMonitor = initialMonitor?.Monitor ?? monitors.FirstOrDefault();
        MonitorPlacementContext context = contextMonitor is not null
            ? ResolveEffectiveContext(contextMonitor)
            : new MonitorPlacementContext(BuiltInLayouts.Default, new GapSettings(outerGapDip, innerGapDip), enableAnimations, animationDurationMs);

        LayoutPresetItemViewModel[] layoutItems = GetLayoutsSnapshot().Select(l => new LayoutPresetItemViewModel(l)).ToArray();
        LayoutPresetItemViewModel? currentSelection = layoutItems.FirstOrDefault(l =>
            string.Equals(l.Id, context.Layout.Id, StringComparison.OrdinalIgnoreCase));

        bool fgEligible = fg != 0 && windowOptions.Any(w => w.Identity?.Handle == fg);

        if (quickLayoutWindow is not null)
        {
            quickLayoutWindow.Closed -= OnQuickLayoutWindowClosed;
            quickLayoutWindow.Close();
            quickLayoutWindow = null;
        }

        quickLayoutWindow = new QuickLayoutWindow();
        quickLayoutWindow.Closed += OnQuickLayoutWindowClosed;
        quickLayoutWindow.OpenForSelection(
            fg,
            monitorItems,
            initialMonitor,
            layoutItems,
            currentSelection,
            windowOptions,
            fgEligible,
            (monitor, layout, assignments) => QuickApplyLayoutAsync(monitor, layout, assignments),
            UndoAsync);
    }

    private void OnQuickLayoutWindowClosed(object? sender, EventArgs e)
    {
        if (sender is QuickLayoutWindow closedWin)
        {
            closedWin.Closed -= OnQuickLayoutWindowClosed;
            if (ReferenceEquals(quickLayoutWindow, closedWin))
                quickLayoutWindow = null;
        }
    }

    public async Task<LayoutApplicationResult> ApplyLayoutAsync(
        MonitorInfo targetMonitor,
        LayoutDefinition layout,
        GapSettings gaps,
        IReadOnlyList<ZoneWindowAssignment> assignments,
        bool? enableAnimationOverride = null)
    {
        var cts = new CancellationTokenSource();
        CancellationTokenSource? old = Interlocked.Exchange(ref activePlacementCts, cts);
        old?.Cancel();
        old?.Dispose();

        LayoutApplicationResult result = await layoutApplicationService.ApplyLayoutAsync(
            targetMonitor,
            layout,
            gaps,
            assignments,
            allowRestoreMaximized: allowRestoreMaximized,
            cancellationToken: cts.Token,
            enableAnimationOverride: enableAnimationOverride ?? enableAnimations);

        StateChanged?.Invoke(this, EventArgs.Empty);
        return result;
    }

    public async Task<LayoutApplicationResult?> QuickApplyLayoutAsync(
        MonitorInfo targetMonitor,
        LayoutDefinition layout,
        IReadOnlyList<ZoneWindowAssignment> assignments)
    {
        if (assignments.Count == 0)
        {
            SetStatus("Quick Layout: Không có cửa sổ nào được chọn; không di chuyển cửa sổ nào.", StatusSeverity.Warning);
            return null;
        }

        MonitorPlacementContext effective = ResolveEffectiveContext(targetMonitor);
        LayoutApplicationResult result = await ApplyLayoutAsync(
            targetMonitor,
            layout,
            effective.Gaps,
            assignments,
            effective.EnableAnimations);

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

    public async Task<ForegroundSnapResult> SnapForegroundAsync(bool snapRight, long? explicitHandle = null)
    {
        long fg = explicitHandle ?? platform.GetForegroundWindowHandle();
        MonitorInfo? targetMonitor = fg != 0 ? platform.GetMonitorForWindow(fg) : null;
        MonitorPlacementContext context = targetMonitor is not null
            ? ResolveEffectiveContext(targetMonitor)
            : new MonitorPlacementContext(BuiltInLayouts.Default, new GapSettings(outerGapDip, innerGapDip), enableAnimations, animationDurationMs);

        ForegroundSnapResult res = await foregroundSnapService.SnapForegroundAsync(
            fg,
            context.Layout,
            context.Gaps,
            snapRight,
            allowRestoreMaximized);

        SetStatus(res.Message, res.Succeeded ? StatusSeverity.Success : StatusSeverity.Warning);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return res;
    }

    public async Task<UndoTransactionResult?> UndoAsync()
    {
        UndoTransactionResult? undoResult = await placementService.UndoLastAsync();
        if (undoResult is null)
        {
            SetStatus("Không có thao tác nào để hoàn tác.", StatusSeverity.Info);
            return null;
        }

        int restoredCount = undoResult.Outcomes.Count(o =>
            o.Status is PlacementStatus.ExactSuccess or PlacementStatus.PartialOrDegraded);
        int skippedCount = undoResult.Outcomes.Count(o => o.Status == PlacementStatus.Skipped);
        int failedCount = undoResult.Outcomes.Count(o => o.Status == PlacementStatus.Failed);

        if (failedCount == 0 && skippedCount == 0)
            SetStatus($"Đã hoàn tác vị trí của {restoredCount} cửa sổ.", StatusSeverity.Success);
        else
            SetStatus($"Hoàn tác xong: {restoredCount} khôi phục, {skippedCount} bỏ qua, {failedCount} lỗi.", StatusSeverity.Warning);

        StateChanged?.Invoke(this, EventArgs.Empty);
        return undoResult;
    }

    public void RequestExit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    public void SetStatus(string message, StatusSeverity severity)
    {
        lastStatusMessage = message;
        lastStatusSeverity = severity;
        StatusChanged?.Invoke(this, (message, severity));
    }

    public void ScheduleSettingsSave()
    {
        isDirty = true;
        if (settingsStore is null || isSettingsWriteProtected || saveDebounceTimer is null)
            return;

        saveDebounceTimer.Stop();
        saveDebounceTimer.Start();
    }

    public async Task SaveSettingsNowAsync()
    {
        if (settingsStore is null || isSettingsWriteProtected)
            return;

        saveDebounceTimer?.Stop();
        AppSettings snapshot;
        lock (stateLock)
        {
            snapshot = BuildSettingsSnapshotLocked();
            isDirty = false;
        }

        SettingsSaveResult saveResult = await settingsStore.SaveAsync(snapshot).ConfigureAwait(false);
        if (!saveResult.Succeeded && !string.IsNullOrWhiteSpace(saveResult.ErrorMessage))
            SetStatus(saveResult.ErrorMessage, StatusSeverity.Warning);
    }

    public async Task FlushSettingsIfDirtyAsync()
    {
        if (isDirty)
            await SaveSettingsNowAsync().ConfigureAwait(false);
    }

    private AppSettings BuildSettingsSnapshotLocked() =>
        new()
        {
            SchemaVersion = AppSettings.CurrentSchemaVersion,
            ThemeMode = themeMode.ToString(),
            ColorPalette = colorPalette.ToString(),
            OuterGapDip = outerGapDip,
            InnerGapDip = innerGapDip,
            SelectedLayoutId = selectedLayoutId,
            AllowRestoreMaximized = allowRestoreMaximized,
            CloseToTray = closeToTray,
            HasShownCloseToTrayNotice = hasShownCloseToTrayNotice,
            HasCompletedStartupConsent = hasCompletedStartupConsent,
            StartMinimizedToTray = startMinimizedToTray,
            EnableAnimations = enableAnimations,
            AnimationDurationMs = animationDurationMs,
            EnableGlobalHotkeys = enableGlobalHotkeys,
            EnableShiftDragOverlay = enableShiftDragOverlay,
            AutoSwitchDisplayProfiles = autoSwitchDisplayProfiles,
            NotifyOnDisplayProfileChange = notifyOnDisplayProfileChange,
            ManualDisplayProfileId = profileManager.ManualProfileId,
            LastActiveDisplayProfileId = profileManager.ActiveProfileId,
            DisplayProfiles = profileManager.ExportToDtos(),
            Hotkeys = configuredHotkeys.ToDictionary(
                kvp => kvp.Key.ToString(),
                kvp => HotkeyGestureDto.FromGesture(kvp.Value),
                StringComparer.OrdinalIgnoreCase),
            PreferredLayoutByMonitor = new Dictionary<string, string>(preferredLayoutByMonitor, StringComparer.OrdinalIgnoreCase),
            CustomLayouts = layouts
                .Where(l => !l.IsBuiltIn)
                .Select(LayoutPresetManager.ToDto)
                .ToList()
        };

    private IReadOnlyList<HotkeyRegistrationResult> ApplyHotkeyState(IntPtr explicitHandle = default)
    {
        IntPtr handle = explicitHandle != IntPtr.Zero ? explicitHandle : (nativeHost?.Handle ?? explicitHostHandle);
        if (handle == IntPtr.Zero)
            return Array.Empty<HotkeyRegistrationResult>();

        if (!enableGlobalHotkeys)
        {
            hotkeyService.UnregisterAll();
            hotkeyStatusMessage = "Phím tắt toàn cục đang tắt.";
            return Array.Empty<HotkeyRegistrationResult>();
        }

        IReadOnlyDictionary<HotkeyAction, HotkeyGesture> snapshot = GetHotkeysSnapshot();
        IReadOnlyList<HotkeyRegistrationResult> results = hotkeyService.RegisterAll(handle.ToInt64(), snapshot);
        HotkeyRegistrationResult[] conflicts = results.Where(r => !r.Succeeded).ToArray();
        hotkeyStatusMessage = conflicts.Length == 0
            ? $"Đã kích hoạt phím tắt: {FormatHotkey(HotkeyAction.QuickLayout)}, {FormatHotkey(HotkeyAction.Undo)}, {FormatHotkey(HotkeyAction.SnapForegroundLeft)}, {FormatHotkey(HotkeyAction.SnapForegroundRight)}."
            : $"Một số phím tắt bị xung đột: {string.Join("; ", conflicts.Select(c => c.Message))}";
        return results;
    }

    private string FormatHotkey(HotkeyAction action)
    {
        lock (stateLock)
            return configuredHotkeys.TryGetValue(action, out HotkeyGesture gesture) ? gesture.FormatDisplay() : string.Empty;
    }

    private void ApplyDragMonitorState()
    {
        if (nativeHost is null && dragMoveMonitorService is null)
            return;

        if (!enableShiftDragOverlay)
        {
            dragMoveMonitorService?.Stop();
            CloseZoneOverlay();
            return;
        }

        dragMoveMonitorService ??= new DragMoveMonitorService(
            platform,
            discoveryService,
            placementService,
            ResolveEffectiveContext,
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
            ApplyDragOverlayUpdate(update);
        else
            dispatcher.BeginInvoke(DispatcherPriority.Send, () => ApplyDragOverlayUpdate(update));
    }

    private void ApplyDragOverlayUpdate(DragOverlayUpdate update)
    {
        if (disposed || update.SequenceId < Volatile.Read(ref lastAppliedOverlaySequence))
            return;

        Volatile.Write(ref lastAppliedOverlaySequence, update.SequenceId);

        if (!update.ShowOverlay || update.Monitor is null || update.Layout is null)
        {
            CloseZoneOverlay();
            return;
        }

        zoneOverlayWindow ??= new ZoneOverlayWindow();
        zoneOverlayWindow.ShowOverlay(update.Monitor.WorkArea, update.Layout, update.HoveredZoneIndex);
    }

    private void CloseZoneOverlay()
    {
        if (zoneOverlayWindow is null)
            return;

        zoneOverlayWindow.HideOverlay();
        zoneOverlayWindow.Close();
        zoneOverlayWindow = null;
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
            if (disposed)
                return;

            ApplyTopologySnapshot(snapshot, emitNotification: true);
            ScheduleSettingsSave();
        }

        Dispatcher? d = Application.Current?.Dispatcher;
        if (d is not null && !d.CheckAccess())
            d.BeginInvoke((Action)ApplyOnUi);
        else
            ApplyOnUi();
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        saveDebounceTimer?.Stop();
        SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
        displayChangeCoordinator.Dispose();

        systemThemeSubscription?.Dispose();
        systemThemeSubscription = null;

        hotkeyService.HotkeyPressed -= OnHotkeyPressed;
        hotkeyService.Dispose();

        dragMoveMonitorService?.Dispose();
        dragMoveMonitorService = null;

        if (nativeHost is not null)
        {
            nativeHost.DisplayEnvironmentSignalReceived -= NotifyDisplayEnvironmentEvent;
            nativeHost.SystemThemeSignalReceived -= RefreshSystemThemeIfActive;
            nativeHost.Dispose();
            nativeHost = null;
        }

        CloseZoneOverlay();

        if (quickLayoutWindow is not null)
        {
            quickLayoutWindow.Closed -= OnQuickLayoutWindowClosed;
            quickLayoutWindow.Close();
            quickLayoutWindow = null;
        }

        try
        {
            activePlacementCts?.Cancel();
            activePlacementCts?.Dispose();
            activePlacementCts = null;
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
