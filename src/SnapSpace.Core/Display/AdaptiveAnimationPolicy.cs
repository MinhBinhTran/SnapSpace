using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Display;

public sealed record MonitorAnimationPolicy(
    bool ShouldAnimate,
    double TargetRefreshRateHz,
    double TargetFrameIntervalMs,
    int DurationMs);

public static class AdaptiveAnimationPolicy
{
    public static MonitorAnimationPolicy Resolve(
        MonitorInfo monitor,
        MonitorProfilePreference? preference,
        bool globalAnimationsEnabled,
        bool systemAnimationsEnabled,
        int defaultDurationMs = 150)
    {
        ArgumentNullException.ThrowIfNull(monitor);

        double rawHz = monitor.RefreshRateHz;
        double effectiveHz = double.IsFinite(rawHz) && rawHz >= 24.0 && rawHz <= 480.0
            ? Math.Clamp(rawHz, 30.0, 240.0)
            : 60.0;

        double intervalMs = 1000.0 / effectiveHz;
        int durationMs = Math.Clamp(preference?.AnimationDurationMs ?? defaultDurationMs, 120, 180);
        bool prefAllows = preference?.EnableAnimations ?? true;
        bool shouldAnimate = systemAnimationsEnabled && globalAnimationsEnabled && prefAllows;

        return new MonitorAnimationPolicy(shouldAnimate, effectiveHz, intervalMs, durationMs);
    }
}
