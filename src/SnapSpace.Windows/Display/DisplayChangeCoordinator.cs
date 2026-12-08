using SnapSpace.Core.Display;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Display;

public sealed class DisplayChangeCoordinator : IDisposable
{
    private readonly IWindowPlatform platform;
    private readonly Action<DisplayTopologySnapshot> onTopologySettled;
    private readonly Action? onBeforeTopologyChange;
    private readonly int debounceMs;
    private readonly object syncLock = new();

    private Timer? coalesceTimer;
    private long generation;
    private bool disposed;
    private string? lastSettledSignature;

    public DisplayChangeCoordinator(
        IWindowPlatform platform,
        Action<DisplayTopologySnapshot> onTopologySettled,
        Action? onBeforeTopologyChange = null,
        int debounceMs = 250)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.onTopologySettled = onTopologySettled ?? throw new ArgumentNullException(nameof(onTopologySettled));
        this.onBeforeTopologyChange = onBeforeTopologyChange;
        this.debounceMs = Math.Clamp(debounceMs, 10, 2000);
    }

    public int SettledEventsCount { get; private set; }

    public void NotifyDisplayEvent(string reason)
    {
        lock (syncLock)
        {
            if (disposed)
                return;

            onBeforeTopologyChange?.Invoke();
            platform.InvalidateMonitorCache();

            long scheduledGeneration = ++generation;
            coalesceTimer?.Dispose();
            coalesceTimer = new Timer(_ => SettleTopology(scheduledGeneration), null, debounceMs, Timeout.Infinite);
        }
    }

    public DisplayTopologySnapshot FlushNowForTest()
    {
        long flushGeneration;
        lock (syncLock)
        {
            flushGeneration = ++generation;
            coalesceTimer?.Dispose();
            coalesceTimer = null;
        }

        return SettleTopology(flushGeneration);
    }

    private DisplayTopologySnapshot SettleTopology(long expectedGeneration)
    {
        lock (syncLock)
        {
            if (disposed || expectedGeneration != generation)
            {
                return DisplayTopologyDetector.Detect(Array.Empty<MonitorInfo>());
            }

            coalesceTimer?.Dispose();
            coalesceTimer = null;
        }

        platform.InvalidateMonitorCache();
        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
        DisplayTopologySnapshot snapshot = DisplayTopologyDetector.Detect(monitors);

        // Ignore transient 0-monitor state (e.g. mid-mode-switch or lid closed).
        if (snapshot.ActiveMonitors.Count == 0)
            return snapshot;

        lock (syncLock)
        {
            if (disposed || expectedGeneration != generation)
                return snapshot;

            lastSettledSignature = snapshot.TopologySignature;
            SettledEventsCount++;
        }

        onTopologySettled(snapshot);
        return snapshot;
    }

    public void Dispose()
    {
        lock (syncLock)
        {
            if (disposed)
                return;
            disposed = true;
            coalesceTimer?.Dispose();
            coalesceTimer = null;
        }
    }
}
