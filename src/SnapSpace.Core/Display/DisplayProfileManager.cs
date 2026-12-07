using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Display;

public sealed class DisplayProfileManager
{
    private readonly List<DisplayProfile> profiles = new();

    public IReadOnlyList<DisplayProfile> Profiles => profiles;
    public string? ActiveProfileId { get; private set; }
    public bool AutoSwitchEnabled { get; set; } = true;
    public string? ManualProfileId { get; set; }

    public DisplayProfile? ActiveProfile =>
        profiles.FirstOrDefault(p => string.Equals(p.Id, ActiveProfileId, StringComparison.OrdinalIgnoreCase));

    public void LoadFromSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        profiles.Clear();
        AutoSwitchEnabled = settings.AutoSwitchDisplayProfiles;
        ManualProfileId = settings.ManualDisplayProfileId;
        ActiveProfileId = settings.LastActiveDisplayProfileId;

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DisplayProfileDto dto in settings.DisplayProfiles)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || !seenIds.Add(dto.Id))
                continue;

            var profile = new DisplayProfile
            {
                Id = dto.Id,
                Name = dto.Name,
                TopologyKind = Enum.TryParse<DisplayTopologyKind>(dto.TopologyKind, true, out var kind)
                    ? kind
                    : DisplayTopologyKind.Unknown,
                TopologySignature = dto.TopologySignature ?? string.Empty,
                MonitorStableIds = dto.MonitorStableIds?.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                    ?? new List<string>(),
                IsAutoCreated = dto.IsAutoCreated,
                DefaultLayoutId = dto.DefaultLayoutId,
                DefaultOuterGapDip = dto.DefaultOuterGapDip,
                DefaultInnerGapDip = dto.DefaultInnerGapDip,
                DefaultEnableAnimations = dto.DefaultEnableAnimations,
                DefaultAnimationDurationMs = dto.DefaultAnimationDurationMs,
                LastUsedUtc = dto.LastUsedUtc
            };

            if (dto.MonitorPreferences is not null)
            {
                foreach ((string key, MonitorProfilePreferenceDto pDto) in dto.MonitorPreferences)
                {
                    if (string.IsNullOrWhiteSpace(key))
                        continue;

                    profile.MonitorPreferences[key] = new MonitorProfilePreference
                    {
                        MonitorStableId = string.IsNullOrWhiteSpace(pDto.MonitorStableId) ? key : pDto.MonitorStableId,
                        MonitorFriendlyName = pDto.MonitorFriendlyName ?? string.Empty,
                        LayoutId = pDto.LayoutId,
                        OuterGapDip = pDto.OuterGapDip,
                        InnerGapDip = pDto.InnerGapDip,
                        EnableAnimations = pDto.EnableAnimations,
                        AnimationDurationMs = pDto.AnimationDurationMs
                    };
                }
            }

            profile.ValidateAndNormalize();
            profiles.Add(profile);
        }
    }

    public List<DisplayProfileDto> ExportToDtos() =>
        profiles.Select(p =>
        {
            p.ValidateAndNormalize();
            return new DisplayProfileDto
            {
                Id = p.Id,
                Name = p.Name,
                TopologyKind = p.TopologyKind.ToString(),
                TopologySignature = p.TopologySignature,
                MonitorStableIds = new List<string>(p.MonitorStableIds),
                IsAutoCreated = p.IsAutoCreated,
                DefaultLayoutId = p.DefaultLayoutId,
                DefaultOuterGapDip = p.DefaultOuterGapDip,
                DefaultInnerGapDip = p.DefaultInnerGapDip,
                DefaultEnableAnimations = p.DefaultEnableAnimations,
                DefaultAnimationDurationMs = p.DefaultAnimationDurationMs,
                LastUsedUtc = p.LastUsedUtc,
                MonitorPreferences = p.MonitorPreferences.ToDictionary(
                    kvp => kvp.Key,
                    kvp => new MonitorProfilePreferenceDto
                    {
                        MonitorStableId = kvp.Value.MonitorStableId,
                        MonitorFriendlyName = kvp.Value.MonitorFriendlyName,
                        LayoutId = kvp.Value.LayoutId,
                        OuterGapDip = kvp.Value.OuterGapDip,
                        InnerGapDip = kvp.Value.InnerGapDip,
                        EnableAnimations = kvp.Value.EnableAnimations,
                        AnimationDurationMs = kvp.Value.AnimationDurationMs
                    },
                    StringComparer.OrdinalIgnoreCase)
            };
        }).ToList();

    public ProfileResolutionResult ResolveForTopology(
        DisplayTopologySnapshot topology,
        AppSettings fallbackDefaults,
        IReadOnlyList<LayoutDefinition> availableLayouts)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(fallbackDefaults);
        ArgumentNullException.ThrowIfNull(availableLayouts);

        // Preserve active profile across transient 0-monitor sleep / lid-close transitions.
        if (topology.ActiveMonitors.Count == 0 && ActiveProfile is DisplayProfile currentActive)
        {
            return new ProfileResolutionResult(currentActive, topology, false, false, "TransientEmptyPreserved");
        }

        string? previousId = ActiveProfileId;

        if (!AutoSwitchEnabled && !string.IsNullOrWhiteSpace(ManualProfileId))
        {
            DisplayProfile? manual = profiles.FirstOrDefault(p =>
                string.Equals(p.Id, ManualProfileId, StringComparison.OrdinalIgnoreCase));
            if (manual is not null)
            {
                manual.LastUsedUtc = DateTimeOffset.UtcNow;
                ActiveProfileId = manual.Id;
                EnsureMonitorEntries(manual, topology, fallbackDefaults, availableLayouts);
                return new ProfileResolutionResult(
                    manual,
                    topology,
                    !string.Equals(previousId, manual.Id, StringComparison.OrdinalIgnoreCase),
                    false,
                    "ManualOverride");
            }
        }

        // 1. Exact TopologySignature match (stable across GDI \\.\DISPLAYx reassignments).
        DisplayProfile? matched = profiles.FirstOrDefault(p =>
            string.Equals(p.TopologySignature, topology.TopologySignature, StringComparison.OrdinalIgnoreCase));
        string reason = "ExactSignature";

        // 2. Fallback: identical TopologyKind + same monitor stable ID set.
        if (matched is null && topology.ActiveMonitors.Count > 0)
        {
            var targetSet = new HashSet<string>(
                topology.ActiveMonitors.Select(m => m.EffectiveStableId),
                StringComparer.OrdinalIgnoreCase);

            matched = profiles.FirstOrDefault(p =>
                p.TopologyKind == topology.Kind
                && p.MonitorStableIds.Count == targetSet.Count
                && targetSet.SetEquals(p.MonitorStableIds));
            reason = "TopologyKindAndMonitorSet";
        }

        bool created = false;
        if (matched is null)
        {
            matched = CreateDefaultProfileForTopology(topology, fallbackDefaults, availableLayouts);
            profiles.Add(matched);
            created = true;
            reason = "CreatedSafeDefault";
        }
        else
        {
            EnsureMonitorEntries(matched, topology, fallbackDefaults, availableLayouts);
        }

        matched.LastUsedUtc = DateTimeOffset.UtcNow;
        ActiveProfileId = matched.Id;

        return new ProfileResolutionResult(
            matched,
            topology,
            !string.Equals(previousId, matched.Id, StringComparison.OrdinalIgnoreCase),
            created,
            reason);
    }

    public DisplayProfile? SelectManualProfile(string profileId)
    {
        DisplayProfile? match = profiles.FirstOrDefault(p =>
            string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            return null;

        ManualProfileId = match.Id;
        ActiveProfileId = match.Id;
        match.LastUsedUtc = DateTimeOffset.UtcNow;
        return match;
    }

    public MonitorProfilePreference GetMonitorPreference(
        DisplayProfile profile,
        MonitorInfo monitor,
        IReadOnlyList<LayoutDefinition> availableLayouts)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(availableLayouts);

        string stableId = monitor.EffectiveStableId;
        if (!profile.MonitorPreferences.TryGetValue(stableId, out MonitorProfilePreference? pref)
            && !profile.MonitorPreferences.TryGetValue(monitor.Id, out pref))
        {
            pref = new MonitorProfilePreference
            {
                MonitorStableId = stableId,
                MonitorFriendlyName = monitor.FriendlyName ?? monitor.DeviceName,
                LayoutId = ResolveValidLayoutId(profile.DefaultLayoutId, availableLayouts),
                OuterGapDip = profile.DefaultOuterGapDip,
                InnerGapDip = profile.DefaultInnerGapDip,
                EnableAnimations = profile.DefaultEnableAnimations,
                AnimationDurationMs = profile.DefaultAnimationDurationMs
            };
        }
        else
        {
            pref = pref.Clone();
            pref.LayoutId = ResolveValidLayoutId(pref.LayoutId, availableLayouts);
        }

        pref.ValidateAndNormalize();
        return pref;
    }

    public void UpdateMonitorPreference(
        DisplayProfile profile,
        MonitorInfo monitor,
        string layoutId,
        int outerGapDip,
        int innerGapDip,
        bool enableAnimations,
        int animationDurationMs)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(monitor);

        string stableId = monitor.EffectiveStableId;
        var pref = new MonitorProfilePreference
        {
            MonitorStableId = stableId,
            MonitorFriendlyName = monitor.FriendlyName ?? monitor.DeviceName,
            LayoutId = layoutId,
            OuterGapDip = outerGapDip,
            InnerGapDip = innerGapDip,
            EnableAnimations = enableAnimations,
            AnimationDurationMs = animationDurationMs
        };
        pref.ValidateAndNormalize();

        profile.MonitorPreferences[stableId] = pref;
        profile.LastUsedUtc = DateTimeOffset.UtcNow;
    }

    private static DisplayProfile CreateDefaultProfileForTopology(
        DisplayTopologySnapshot topology,
        AppSettings fallbackDefaults,
        IReadOnlyList<LayoutDefinition> availableLayouts)
    {
        string baseName = topology.Kind switch
        {
            DisplayTopologyKind.LaptopOnly => "Laptop Only",
            DisplayTopologyKind.ExternalOnly => "External Monitor Only",
            DisplayTopologyKind.Extended => "Dual Display (Extended)",
            DisplayTopologyKind.Duplicated => "Duplicated Display",
            DisplayTopologyKind.MultiMonitor => $"Multi-Monitor ({topology.ActiveMonitors.Count})",
            _ => "Default Display"
        };

        string validDefaultLayout = ResolveValidLayoutId(fallbackDefaults.SelectedLayoutId, availableLayouts);
        var profile = new DisplayProfile
        {
            Id = $"profile-{Guid.NewGuid():N}",
            Name = baseName,
            TopologyKind = topology.Kind,
            TopologySignature = topology.TopologySignature,
            MonitorStableIds = topology.ActiveMonitors.Select(m => m.EffectiveStableId).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            IsAutoCreated = true,
            DefaultLayoutId = validDefaultLayout,
            DefaultOuterGapDip = fallbackDefaults.OuterGapDip,
            DefaultInnerGapDip = fallbackDefaults.InnerGapDip,
            DefaultEnableAnimations = fallbackDefaults.EnableAnimations,
            DefaultAnimationDurationMs = fallbackDefaults.AnimationDurationMs,
            LastUsedUtc = DateTimeOffset.UtcNow
        };

        EnsureMonitorEntries(profile, topology, fallbackDefaults, availableLayouts);
        profile.ValidateAndNormalize();
        return profile;
    }

    private static void EnsureMonitorEntries(
        DisplayProfile profile,
        DisplayTopologySnapshot topology,
        AppSettings fallbackDefaults,
        IReadOnlyList<LayoutDefinition> availableLayouts)
    {
        foreach (MonitorInfo monitor in topology.ActiveMonitors)
        {
            string stableId = monitor.EffectiveStableId;
            if (profile.MonitorPreferences.ContainsKey(stableId))
                continue;

            // Migrate legacy v1 PreferredLayoutByMonitor if present for this monitor.
            string preferredLayout = profile.DefaultLayoutId;
            if (fallbackDefaults.PreferredLayoutByMonitor.TryGetValue(stableId, out string? v1Layout)
                || fallbackDefaults.PreferredLayoutByMonitor.TryGetValue(monitor.Id, out v1Layout))
            {
                preferredLayout = ResolveValidLayoutId(v1Layout, availableLayouts);
            }

            // Also migrate from legacy GDI-keyed entry in the same profile if monitor reconnected.
            if (profile.MonitorPreferences.TryGetValue(monitor.Id, out MonitorProfilePreference? legacyPref))
            {
                MonitorProfilePreference cloned = legacyPref.Clone();
                cloned.MonitorStableId = stableId;
                cloned.MonitorFriendlyName = monitor.FriendlyName ?? monitor.DeviceName;
                cloned.ValidateAndNormalize();
                profile.MonitorPreferences[stableId] = cloned;
                continue;
            }

            var pref = new MonitorProfilePreference
            {
                MonitorStableId = stableId,
                MonitorFriendlyName = monitor.FriendlyName ?? monitor.DeviceName,
                LayoutId = preferredLayout,
                OuterGapDip = profile.DefaultOuterGapDip,
                InnerGapDip = profile.DefaultInnerGapDip,
                EnableAnimations = profile.DefaultEnableAnimations,
                AnimationDurationMs = profile.DefaultAnimationDurationMs
            };
            pref.ValidateAndNormalize();
            profile.MonitorPreferences[stableId] = pref;
        }
    }

    private static string ResolveValidLayoutId(string? candidateId, IReadOnlyList<LayoutDefinition> availableLayouts)
    {
        if (!string.IsNullOrWhiteSpace(candidateId)
            && availableLayouts.Any(l => string.Equals(l.Id, candidateId, StringComparison.OrdinalIgnoreCase)))
        {
            return candidateId;
        }

        return availableLayouts.FirstOrDefault(l => string.Equals(l.Id, BuiltInLayouts.Default.Id, StringComparison.OrdinalIgnoreCase))?.Id
            ?? availableLayouts.FirstOrDefault()?.Id
            ?? BuiltInLayouts.Default.Id;
    }
}
