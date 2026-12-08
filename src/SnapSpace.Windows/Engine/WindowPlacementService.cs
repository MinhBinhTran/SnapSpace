using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Engine;

public sealed record WindowPlacementOptions(
    int LivenessTimeoutMs = 250,
    int RestoreTimeoutMs = 300,
    int SettleDelayMs = 35,
    int MaxSettleChecks = 3,
    int MaxVisibleDeviationPx = 1,
    int MaxUndoDepth = 10,
    bool EnableAnimations = false,
    int AnimationDurationMs = 150);

public sealed class WindowPlacementService
{
    private const SetWindowPosFlags PlacementFlags =
        SetWindowPosFlags.NoZOrder | SetWindowPosFlags.NoActivate | SetWindowPosFlags.NoOwnerZOrder;

    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly WindowPlacementOptions options;
    private readonly IAnimationPacer pacer;
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private volatile bool animationsEnabled;

    public WindowPlacementService(
        IWindowPlatform platform,
        WindowDiscoveryService? discoveryService = null,
        WindowPlacementOptions? options = null,
        IAnimationPacer? pacer = null)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.discoveryService = discoveryService ?? new WindowDiscoveryService(platform);
        this.options = options ?? new WindowPlacementOptions();
        this.pacer = pacer ?? HighResolutionAnimationPacer.Instance;
        animationsEnabled = this.options.EnableAnimations;
        UndoHistory = new UndoHistory(this.options.MaxUndoDepth);
    }

    public UndoHistory UndoHistory { get; }

    public bool CanUndo => UndoHistory.CanUndo;

    public AnimationTelemetry? LastAnimationTelemetry { get; private set; }

    public bool AnimationsEnabled
    {
        get => animationsEnabled;
        set => animationsEnabled = value;
    }

    private sealed class PendingPlacementItem
    {
        public required int RequestIndex { get; init; }
        public required WindowPlacementRequest Request { get; init; }
        public required MonitorInfo TargetMonitor { get; init; }
        public required WindowCandidate Candidate { get; init; }
        public required WindowUndoSnapshot Snapshot { get; init; }
        public bool StateModified { get; set; }
        public PhysicalRect PreNative { get; set; }
        public FrameOffsets InitialOffsets { get; set; }
        public bool InitialDwmSucceeded { get; set; }
        public PhysicalRect EffectiveTarget { get; set; }
        public PhysicalRect NativeTarget { get; set; }
        public bool EligibleForAnimation { get; set; }
        public double AnimationIntervalMs { get; set; } = 16.667;
        public int AnimationDurationMs { get; set; } = 150;
        public double NextAnimationDeadlineMs { get; set; }
        public PhysicalRect LastAnimatedRect { get; set; }
        public bool Completed { get; set; }
        public WindowPlacementOutcome? Outcome { get; set; }
    }

    public async Task<BatchPlacementResult> ApplyBatchAsync(
        IReadOnlyList<WindowPlacementRequest> requests,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requests);

        Guid operationId = Guid.NewGuid();
        if (requests.Count == 0)
            return new BatchPlacementResult(operationId, Array.Empty<WindowPlacementOutcome>(), false);

        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
            var outcomes = new WindowPlacementOutcome?[requests.Count];
            var pending = new List<PendingPlacementItem>(requests.Count);
            bool recorded = false;

            try
            {
                // Phase 1: Pre-flight validation, snapshot capture, and shared maximized restore.
                var restoredPending = new List<PendingPlacementItem>();
                for (int i = 0; i < requests.Count; i++)
                {
                    WindowPlacementRequest request = requests[i];
                    if (cancellationToken.IsCancellationRequested)
                    {
                        outcomes[i] = CreateOutcome(
                            operationId,
                            request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Operation cancelled before processing this window.");
                        continue;
                    }

                    (WindowPlacementOutcome? immediateOutcome, PendingPlacementItem? item) =
                        PrepareRequest(operationId, i, request, monitors);
                    if (immediateOutcome is not null)
                    {
                        outcomes[i] = immediateOutcome;
                        continue;
                    }

                    if (item is not null)
                    {
                        pending.Add(item);
                        if (item.Candidate.VisualState == WindowVisualState.Maximized)
                            restoredPending.Add(item);
                    }
                }

                if (restoredPending.Count > 0)
                    await WaitForWindowsRestoredBatchAsync(restoredPending, cancellationToken).ConfigureAwait(false);

                // Resolve pre-native bounds, DWM frame offsets, and native targets for all remaining windows.
                var activeItems = new List<PendingPlacementItem>(pending.Count);
                foreach (PendingPlacementItem item in pending)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        item.Outcome = CreateOutcome(
                            operationId,
                            item.Request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Operation cancelled.",
                            targetMonitor: item.TargetMonitor,
                            stateModified: item.StateModified);
                        item.Completed = true;
                        continue;
                    }

                    if (item.Candidate.VisualState == WindowVisualState.Maximized
                        && !platform.VerifyWindowIdentity(item.Request.Window))
                    {
                        item.Outcome = CreateOutcome(
                            operationId,
                            item.Request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.InvalidIdentity,
                            "Window closed or identity changed after restore.",
                            targetMonitor: item.TargetMonitor,
                            stateModified: item.StateModified);
                        item.Completed = true;
                        continue;
                    }

                    if (!PrepareGeometry(operationId, item))
                    {
                        item.Completed = true;
                        continue;
                    }

                    activeItems.Add(item);
                }

                // Phase 2: Synchronized adaptive high-refresh-rate animation.
                List<PendingPlacementItem> animatable = activeItems
                    .Where(item => item.EligibleForAnimation)
                    .ToList();

                if (animatable.Count > 0 && !cancellationToken.IsCancellationRequested)
                {
                    await AnimateBatchAsync(animatable, cancellationToken).ConfigureAwait(false);
                }

                // Phase 3: Exact final placement, shared settle readback, and DPI correction.
                var placedItems = new List<PendingPlacementItem>(activeItems.Count);
                foreach (PendingPlacementItem item in activeItems)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        item.Outcome = CreateOutcome(
                            operationId,
                            item.Request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Operation cancelled before final placement.",
                            targetMonitor: item.TargetMonitor,
                            stateModified: item.StateModified);
                        item.Completed = true;
                        continue;
                    }

                    if (!IsWindowIdentityIntact(item.Request.Window))
                    {
                        item.Outcome = CreateOutcome(
                            operationId,
                            item.Request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.InvalidIdentity,
                            "Window closed or identity changed before placement.",
                            targetMonitor: item.TargetMonitor,
                            stateModified: item.StateModified);
                        item.Completed = true;
                        continue;
                    }

                    if (!platform.TrySetWindowPos(item.Request.Window.Handle, item.NativeTarget, PlacementFlags, out int setPosError))
                    {
                        if (!item.StateModified
                            && platform.TryGetWindowBounds(item.Request.Window.Handle, out PhysicalRect checkNative, out _, out _, out _)
                            && checkNative != item.PreNative)
                        {
                            item.StateModified = true;
                        }

                        PlacementReasonCode reason = setPosError == NativeConstants.ErrorAccessDenied
                            ? PlacementReasonCode.AccessDenied
                            : PlacementReasonCode.NativeError;
                        item.Outcome = CreateOutcome(
                            operationId,
                            item.Request,
                            PlacementStatus.Failed,
                            reason,
                            "SetWindowPos failed.",
                            targetMonitor: item.TargetMonitor,
                            stateModified: item.StateModified,
                            nativeErrorCode: setPosError);
                        item.Completed = true;
                        continue;
                    }

                    item.StateModified = true;
                    placedItems.Add(item);
                }

                if (placedItems.Count > 0)
                {
                    await VerifyAndCorrectPlacedBatchAsync(operationId, placedItems, cancellationToken)
                        .ConfigureAwait(false);
                }

                foreach (PendingPlacementItem item in pending)
                {
                    outcomes[item.RequestIndex] = item.Outcome ?? CreateOutcome(
                        operationId,
                        item.Request,
                        PlacementStatus.Failed,
                        PlacementReasonCode.NativeError,
                        "Placement did not produce an outcome.",
                        targetMonitor: item.TargetMonitor,
                        stateModified: item.StateModified);
                }
            }
            catch (OperationCanceledException)
            {
                for (int i = 0; i < requests.Count; i++)
                {
                    if (outcomes[i] is not null)
                        continue;

                    PendingPlacementItem? matched = pending.FirstOrDefault(p => p.RequestIndex == i);
                    outcomes[i] = matched?.Outcome ?? CreateOutcome(
                        operationId,
                        requests[i],
                        PlacementStatus.Skipped,
                        PlacementReasonCode.Cancelled,
                        "Operation cancelled.",
                        targetMonitor: matched?.TargetMonitor,
                        stateModified: matched?.StateModified ?? false);
                }
            }
            finally
            {
                var undoSnapshots = pending
                    .Where(p => p.StateModified)
                    .Select(p => p.Snapshot)
                    .ToList();

                if (undoSnapshots.Count > 0)
                {
                    UndoHistory.Push(new UndoTransaction(operationId, DateTimeOffset.UtcNow, undoSnapshots));
                    recorded = true;
                }
            }

            return new BatchPlacementResult(
                operationId,
                outcomes.Select((o, idx) => o ?? CreateOutcome(
                    operationId,
                    requests[idx],
                    PlacementStatus.Skipped,
                    PlacementReasonCode.Cancelled,
                    "Operation cancelled.")).ToArray(),
                recorded);
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async Task<UndoTransactionResult?> UndoLastAsync(CancellationToken cancellationToken = default)
    {
        await operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!UndoHistory.TryPop(out UndoTransaction? transaction) || transaction is null)
                return null;

            var outcomes = new List<UndoWindowOutcome>(transaction.Snapshots.Count);
            var recoverableRemaining = new List<WindowUndoSnapshot>();
            int processedCount = 0;

            try
            {
                IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();

                foreach (WindowUndoSnapshot snapshot in transaction.Snapshots)
                {
                    processedCount++;
                    if (cancellationToken.IsCancellationRequested)
                    {
                        outcomes.Add(new UndoWindowOutcome(
                            snapshot.Identity,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Undo cancelled.",
                            null));
                        recoverableRemaining.Add(snapshot);
                        continue;
                    }

                    try
                    {
                        (UndoWindowOutcome outcome, bool shouldRetainSnapshot) =
                            await RestoreSnapshotAsync(snapshot, monitors, cancellationToken).ConfigureAwait(false);

                        outcomes.Add(outcome);
                        if (shouldRetainSnapshot)
                            recoverableRemaining.Add(snapshot);
                    }
                    catch (OperationCanceledException)
                    {
                        outcomes.Add(new UndoWindowOutcome(
                            snapshot.Identity,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Undo cancelled.",
                            null));
                        recoverableRemaining.Add(snapshot);
                    }
                    catch (Exception ex)
                    {
                        outcomes.Add(new UndoWindowOutcome(
                            snapshot.Identity,
                            PlacementStatus.Failed,
                            PlacementReasonCode.NativeError,
                            $"Undo failed safely: {ex.Message}",
                            null));
                        recoverableRemaining.Add(snapshot);
                    }
                }
            }
            finally
            {
                for (int i = processedCount; i < transaction.Snapshots.Count; i++)
                    recoverableRemaining.Add(transaction.Snapshots[i]);

                if (recoverableRemaining.Count > 0)
                {
                    UndoHistory.Push(new UndoTransaction(
                        transaction.OperationId,
                        transaction.CreatedAtUtc,
                        recoverableRemaining));
                }
            }

            return new UndoTransactionResult(transaction.OperationId, outcomes);
        }
        finally
        {
            operationGate.Release();
        }
    }

    private (WindowPlacementOutcome? ImmediateOutcome, PendingPlacementItem? Item) PrepareRequest(
        Guid operationId,
        int index,
        WindowPlacementRequest request,
        IReadOnlyList<MonitorInfo> monitors)
    {
        if (!request.TargetVisibleBounds.IsValid)
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                PlacementReasonCode.InvalidGeometry,
                "Target visible bounds are invalid."), null);
        }

        MonitorInfo? targetMonitor = ResolveTargetMonitor(request, monitors);
        if (targetMonitor is null)
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                PlacementReasonCode.MonitorChanged,
                "Target monitor could not be resolved."), null);
        }

        if (!targetMonitor.WorkArea.Contains(request.TargetVisibleBounds))
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                PlacementReasonCode.InvalidGeometry,
                "Target visible bounds extend outside the target monitor work area.",
                targetMonitor: targetMonitor), null);
        }

        RawWindowRecord? current = platform.InspectWindow(request.Window.Handle);
        if (current is null || !current.IsValidHandle)
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Skipped,
                PlacementReasonCode.InvalidIdentity,
                "Window handle is no longer valid.",
                targetMonitor: targetMonitor), null);
        }

        if (!current.Identity.Matches(request.Window))
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Skipped,
                PlacementReasonCode.InvalidIdentity,
                "Window identity mismatch detected; skipping to avoid modifying a reused handle.",
                targetMonitor: targetMonitor), null);
        }

        var discoveryOptions = new WindowDiscoveryOptions(
            IncludeMaximized: request.AllowRestoreMaximized,
            IncludeNonResizable: request.AllowMoveNonResizable);
        WindowCandidate candidate = discoveryService.Evaluate(current, discoveryOptions);
        if (!candidate.IsEligible)
        {
            PlacementReasonCode reason = MapSkipReason(candidate.SkipReason);
            PlacementStatus status = candidate.SkipReason == WindowSkipReason.AccessDenied
                ? PlacementStatus.Failed
                : PlacementStatus.Skipped;
            return (CreateOutcome(
                operationId,
                request,
                status,
                reason,
                $"Window is not eligible for placement ({candidate.SkipReason}).",
                targetMonitor: targetMonitor), null);
        }

        if (!platform.IsWindowAlive(request.Window.Handle, options.LivenessTimeoutMs))
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                PlacementReasonCode.Timeout,
                "Target window did not respond within the liveness timeout.",
                targetMonitor: targetMonitor), null);
        }

        if (!platform.TryGetWindowPlacement(request.Window.Handle, out RawWindowPlacement rawPlacement, out int placementError))
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                placementError == NativeConstants.ErrorAccessDenied ? PlacementReasonCode.AccessDenied : PlacementReasonCode.NativeError,
                "Failed to capture pre-change WINDOWPLACEMENT snapshot.",
                targetMonitor: targetMonitor,
                nativeErrorCode: placementError), null);
        }

        var snapshot = new WindowUndoSnapshot(
            current.Identity,
            rawPlacement,
            current.MonitorId,
            current.NativeBounds,
            current.VisibleBounds,
            candidate.VisualState);

        bool stateModified = false;
        if (candidate.VisualState == WindowVisualState.Maximized)
        {
            if (!platform.TryRestoreWindow(request.Window.Handle, out int restoreError))
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.Failed,
                    PlacementReasonCode.NativeError,
                    "Failed to restore maximized window before placement.",
                    targetMonitor: targetMonitor,
                    nativeErrorCode: restoreError), null);
            }

            stateModified = true;
        }

        return (null, new PendingPlacementItem
        {
            RequestIndex = index,
            Request = request,
            TargetMonitor = targetMonitor,
            Candidate = candidate,
            Snapshot = snapshot,
            StateModified = stateModified
        });
    }

    private bool PrepareGeometry(Guid operationId, PendingPlacementItem item)
    {
        if (!platform.TryGetWindowBounds(
                item.Request.Window.Handle,
                out PhysicalRect preNative,
                out PhysicalRect? preVisible,
                out bool dwmSucceeded,
                out int boundsError))
        {
            item.Outcome = CreateOutcome(
                operationId,
                item.Request,
                PlacementStatus.Failed,
                PlacementReasonCode.NativeError,
                "Failed to read current window bounds.",
                targetMonitor: item.TargetMonitor,
                stateModified: item.StateModified,
                nativeErrorCode: boundsError);
            return false;
        }

        FrameOffsets initialOffsets = dwmSucceeded && preVisible is PhysicalRect vis && vis.IsValid
            ? FrameOffsets.FromBounds(preNative, vis)
            : FrameOffsets.Zero;

        PhysicalRect effectiveTarget = item.Request.TargetVisibleBounds;
        if (!item.Candidate.IsResizable && item.Request.AllowMoveNonResizable)
        {
            int width = Math.Min(preVisible?.Width ?? preNative.Width, item.Request.TargetVisibleBounds.Width);
            int height = Math.Min(preVisible?.Height ?? preNative.Height, item.Request.TargetVisibleBounds.Height);
            if (!PhysicalRect.TryFromLocationAndSize(
                    item.Request.TargetVisibleBounds.Left,
                    item.Request.TargetVisibleBounds.Top,
                    width,
                    height,
                    out effectiveTarget))
            {
                item.Outcome = CreateOutcome(
                    operationId,
                    item.Request,
                    PlacementStatus.Failed,
                    PlacementReasonCode.InvalidGeometry,
                    "Could not compute valid non-resizable target bounds.",
                    targetMonitor: item.TargetMonitor,
                    stateModified: item.StateModified);
                return false;
            }
        }

        if (!initialOffsets.TryToNativeTarget(effectiveTarget, out PhysicalRect nativeTarget))
        {
            item.Outcome = CreateOutcome(
                operationId,
                item.Request,
                PlacementStatus.Failed,
                PlacementReasonCode.InvalidGeometry,
                "Compensated native target rectangle overflowed or became invalid.",
                targetMonitor: item.TargetMonitor,
                stateModified: item.StateModified);
            return false;
        }

        item.PreNative = preNative;
        item.InitialOffsets = initialOffsets;
        item.InitialDwmSucceeded = dwmSucceeded;
        item.EffectiveTarget = effectiveTarget;
        item.NativeTarget = nativeTarget;
        item.LastAnimatedRect = preNative;

        bool enableForItem = item.Request.EnableAnimationOverride ?? animationsEnabled;
        MonitorAnimationPolicy policy = AdaptiveAnimationPolicy.Resolve(
            item.TargetMonitor,
            null,
            enableForItem,
            platform.IsSystemAnimationEnabled(),
            item.Request.AnimationDurationMsOverride ?? options.AnimationDurationMs);

        item.AnimationIntervalMs = policy.TargetFrameIntervalMs;
        item.AnimationDurationMs = policy.DurationMs;
        item.NextAnimationDeadlineMs = 0.0;

        item.EligibleForAnimation = policy.ShouldAnimate
            && item.Candidate.IsResizable
            && item.Candidate.VisualState == WindowVisualState.Normal
            && string.Equals(item.Snapshot.MonitorId, item.TargetMonitor.Id, StringComparison.OrdinalIgnoreCase)
            && preNative.IsValid
            && preNative != nativeTarget;

        return true;
    }

    private async Task AnimateBatchAsync(
        List<PendingPlacementItem> items,
        CancellationToken cancellationToken)
    {
        int totalMs = items.Max(i => i.AnimationDurationMs);
        double detectedHz = ResolveEffectiveRefreshRateHz(items);
        double baseIntervalMs = items.Min(i => i.AnimationIntervalMs);
        double effectiveIntervalMs = baseIntervalMs;

        long startTs = pacer.GetTimestamp();

        int appliedFrames = 0;
        int skippedOverdue = 0;
        int cadenceStepDowns = 0;
        bool fellBackToDirect = false;
        int consecutiveSlowFrames = 0;
        var frameIntervals = new List<double>(32);
        long? prevFrameTs = null;

        var frameUpdates = new List<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)>(items.Count);
        var frameItems = new List<PendingPlacementItem>(items.Count);

        while (!cancellationToken.IsCancellationRequested)
        {
            double elapsedMs = pacer.GetElapsedMs(startTs);
            if (elapsedMs >= totalMs)
                break;

            frameUpdates.Clear();
            frameItems.Clear();

            double nextWakeupMs = totalMs;
            bool anyDue = false;

            foreach (PendingPlacementItem item in items)
            {
                if (elapsedMs >= item.AnimationDurationMs)
                    continue;

                // Skip overdue deadlines per monitor independently (supports mixed refresh rates).
                if (elapsedMs > item.NextAnimationDeadlineMs + item.AnimationIntervalMs)
                {
                    int missed = (int)Math.Floor((elapsedMs - item.NextAnimationDeadlineMs) / item.AnimationIntervalMs);
                    if (missed > 0)
                    {
                        skippedOverdue += missed;
                        item.NextAnimationDeadlineMs += missed * item.AnimationIntervalMs;
                    }
                }

                if (elapsedMs + 0.5 < item.NextAnimationDeadlineMs)
                {
                    nextWakeupMs = Math.Min(nextWakeupMs, item.NextAnimationDeadlineMs);
                    continue;
                }

                anyDue = true;
                item.NextAnimationDeadlineMs += item.AnimationIntervalMs;
                nextWakeupMs = Math.Min(nextWakeupMs, item.NextAnimationDeadlineMs);

                if (!platform.VerifyWindowIdentity(item.Request.Window))
                    continue;

                double t = Math.Clamp(elapsedMs / item.AnimationDurationMs, 0.0, 1.0);
                if (t >= 0.995)
                    continue;

                double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
                PhysicalRect startRect = item.PreNative;
                PhysicalRect endRect = item.NativeTarget;

                int left = startRect.Left + (int)Math.Round((endRect.Left - startRect.Left) * eased);
                int top = startRect.Top + (int)Math.Round((endRect.Top - startRect.Top) * eased);
                int right = startRect.Right + (int)Math.Round((endRect.Right - startRect.Right) * eased);
                int bottom = startRect.Bottom + (int)Math.Round((endRect.Bottom - startRect.Bottom) * eased);

                if (PhysicalRect.TryFromLocationAndSize(left, top, right - left, bottom - top, out PhysicalRect frameRect)
                    && frameRect != item.LastAnimatedRect
                    && frameRect != endRect)
                {
                    frameUpdates.Add((item.Request.Window.Handle, frameRect, PlacementFlags));
                    frameItems.Add(item);
                }
            }

            if (frameUpdates.Count > 0)
            {
                long callStartTs = pacer.GetTimestamp();
                bool batchOk = platform.TrySetWindowPosBatch(frameUpdates, out _);
                double callDurationMs = pacer.GetElapsedMs(callStartTs);

                if (batchOk)
                {
                    for (int i = 0; i < frameItems.Count; i++)
                    {
                        frameItems[i].LastAnimatedRect = frameUpdates[i].NativeRect;
                        frameItems[i].StateModified = true;
                    }
                }
                else
                {
                    // Fall back to individual updates so one failing window does not break siblings.
                    for (int i = 0; i < frameItems.Count; i++)
                    {
                        if (platform.TrySetWindowPos(frameItems[i].Request.Window.Handle, frameUpdates[i].NativeRect, PlacementFlags, out _))
                        {
                            frameItems[i].LastAnimatedRect = frameUpdates[i].NativeRect;
                            frameItems[i].StateModified = true;
                        }
                    }
                }

                long frameDoneTs = pacer.GetTimestamp();
                if (prevFrameTs is long prev)
                    frameIntervals.Add(pacer.GetElapsedMs(prev));
                prevFrameTs = frameDoneTs;
                appliedFrames++;

                // Adaptive fallback if external windows cannot keep up with monitor refresh rate.
                if (callDurationMs > Math.Max(45.0, totalMs * 0.35))
                {
                    fellBackToDirect = true;
                    break;
                }

                if (callDurationMs > effectiveIntervalMs * 1.25)
                {
                    consecutiveSlowFrames++;
                    if (consecutiveSlowFrames >= 2 && effectiveIntervalMs < 33.3)
                    {
                        effectiveIntervalMs = Math.Min(33.3, effectiveIntervalMs * 2.0);
                        foreach (PendingPlacementItem item in items)
                        {
                            if (item.AnimationIntervalMs < effectiveIntervalMs)
                                item.AnimationIntervalMs = effectiveIntervalMs;
                        }
                        cadenceStepDowns++;
                        consecutiveSlowFrames = 0;
                    }
                }
                else
                {
                    consecutiveSlowFrames = 0;
                }
            }
            else if (!anyDue && nextWakeupMs >= totalMs)
            {
                break;
            }

            double waitMs = Math.Min(nextWakeupMs, totalMs) - pacer.GetElapsedMs(startTs);
            if (waitMs > 0.5)
            {
                try
                {
                    await pacer.WaitAsync(waitMs, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        LastAnimationTelemetry = new AnimationTelemetry(
            detectedHz,
            Math.Round(baseIntervalMs, 3),
            Math.Round(effectiveIntervalMs, 3),
            appliedFrames,
            skippedOverdue,
            cadenceStepDowns,
            fellBackToDirect,
            Math.Round(pacer.GetElapsedMs(startTs), 2),
            frameIntervals);
    }

    private static double ResolveEffectiveRefreshRateHz(IReadOnlyList<PendingPlacementItem> items)
    {
        double bestHz = 0.0;
        foreach (PendingPlacementItem item in items)
        {
            double hz = item.TargetMonitor.RefreshRateHz;
            if (double.IsFinite(hz) && hz >= 24.0 && hz <= 480.0)
                bestHz = bestHz <= 0.0 ? hz : Math.Max(bestHz, hz);
        }

        return bestHz > 0.0 ? Math.Clamp(bestHz, 30.0, 240.0) : 60.0;
    }

    private async Task VerifyAndCorrectPlacedBatchAsync(
        Guid operationId,
        List<PendingPlacementItem> placedItems,
        CancellationToken cancellationToken)
    {
        Dictionary<long, (PhysicalRect NativeBounds, PhysicalRect? VisibleBounds, bool DwmSucceeded)> settled =
            await ReadSettledBoundsBatchAsync(placedItems.Select(p => p.Request.Window.Handle).ToArray(), cancellationToken)
                .ConfigureAwait(false);

        var correctedItems = new List<PendingPlacementItem>();
        foreach (PendingPlacementItem item in placedItems)
        {
            if (!settled.TryGetValue(item.Request.Window.Handle, out var bounds))
                continue;

            if (bounds.DwmSucceeded && bounds.VisibleBounds is PhysicalRect settledVisible && settledVisible.IsValid)
            {
                FrameOffsets updatedOffsets = FrameOffsets.FromBounds(bounds.NativeBounds, settledVisible);
                int currentDeviation = item.EffectiveTarget.MaxEdgeDeviation(settledVisible);

                if (updatedOffsets != item.InitialOffsets
                    && currentDeviation > options.MaxVisibleDeviationPx
                    && updatedOffsets.TryToNativeTarget(item.EffectiveTarget, out PhysicalRect correctedNative)
                    && IsWindowIdentityIntact(item.Request.Window)
                    && platform.TrySetWindowPos(item.Request.Window.Handle, correctedNative, PlacementFlags, out _))
                {
                    correctedItems.Add(item);
                }
            }
        }

        Dictionary<long, (PhysicalRect NativeBounds, PhysicalRect? VisibleBounds, bool DwmSucceeded)>? reSettled = null;
        if (correctedItems.Count > 0)
        {
            reSettled = await ReadSettledBoundsBatchAsync(
                correctedItems.Select(p => p.Request.Window.Handle).ToArray(),
                cancellationToken).ConfigureAwait(false);
        }

        foreach (PendingPlacementItem item in placedItems)
        {
            bool appliedDpiCorrection = correctedItems.Contains(item);
            var finalBounds = appliedDpiCorrection && reSettled is not null
                && reSettled.TryGetValue(item.Request.Window.Handle, out var afterCorr)
                ? afterCorr
                : settled.GetValueOrDefault(item.Request.Window.Handle);

            if (!item.InitialDwmSucceeded || !finalBounds.DwmSucceeded || finalBounds.VisibleBounds is null || !finalBounds.VisibleBounds.Value.IsValid)
            {
                item.Outcome = CreateOutcome(
                    operationId,
                    item.Request,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.DwmUnavailable,
                    "Placement executed without verified DWM extended frame bounds.",
                    actualVisibleBounds: finalBounds.VisibleBounds,
                    actualNativeBounds: finalBounds.NativeBounds,
                    targetMonitor: item.TargetMonitor,
                    stateModified: true,
                    appliedDpiCorrection: appliedDpiCorrection);
                item.Completed = true;
                continue;
            }

            int deviation = item.EffectiveTarget.MaxEdgeDeviation(finalBounds.VisibleBounds.Value);
            if (deviation <= options.MaxVisibleDeviationPx && item.Candidate.IsResizable)
            {
                item.Outcome = CreateOutcome(
                    operationId,
                    item.Request,
                    PlacementStatus.ExactSuccess,
                    PlacementReasonCode.None,
                    "Window placed within visible-edge tolerance.",
                    actualVisibleBounds: finalBounds.VisibleBounds.Value,
                    actualNativeBounds: finalBounds.NativeBounds,
                    maxEdgeDeviationPx: deviation,
                    targetMonitor: item.TargetMonitor,
                    stateModified: true,
                    appliedDpiCorrection: appliedDpiCorrection);
            }
            else
            {
                item.Outcome = CreateOutcome(
                    operationId,
                    item.Request,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.SizeConstraint,
                    item.Candidate.IsResizable
                        ? $"Actual visible bounds deviated by {deviation}px (window size or position constraint)."
                        : "Non-resizable window moved without resizing.",
                    actualVisibleBounds: finalBounds.VisibleBounds.Value,
                    actualNativeBounds: finalBounds.NativeBounds,
                    maxEdgeDeviationPx: deviation,
                    targetMonitor: item.TargetMonitor,
                    stateModified: true,
                    appliedDpiCorrection: appliedDpiCorrection);
            }

            item.Completed = true;
        }
    }

    private async Task WaitForWindowsRestoredBatchAsync(
        List<PendingPlacementItem> items,
        CancellationToken cancellationToken)
    {
        if (options.SettleDelayMs <= 0)
            return;

        int elapsed = 0;
        while (elapsed < options.RestoreTimeoutMs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            bool anyStillZoomed = false;
            foreach (PendingPlacementItem item in items)
            {
                RawWindowRecord? state = platform.InspectWindow(item.Request.Window.Handle);
                if (state is not null && state.IsZoomed)
                {
                    anyStillZoomed = true;
                    break;
                }
            }

            if (!anyStillZoomed)
                return;

            int step = Math.Min(options.SettleDelayMs, options.RestoreTimeoutMs - elapsed);
            await Task.Delay(step, cancellationToken).ConfigureAwait(false);
            elapsed += step;
        }
    }

    private async Task<Dictionary<long, (PhysicalRect NativeBounds, PhysicalRect? VisibleBounds, bool DwmSucceeded)>> ReadSettledBoundsBatchAsync(
        IReadOnlyList<long> handles,
        CancellationToken cancellationToken)
    {
        var results = new Dictionary<long, (PhysicalRect NativeBounds, PhysicalRect? VisibleBounds, bool DwmSucceeded)>(handles.Count);
        var pending = new HashSet<long>(handles);

        int checks = Math.Max(1, options.MaxSettleChecks);
        for (int i = 0; i < checks && pending.Count > 0; i++)
        {
            if (options.SettleDelayMs > 0)
                await Task.Delay(options.SettleDelayMs, cancellationToken).ConfigureAwait(false);

            foreach (long handle in pending.ToArray())
            {
                if (!platform.TryGetWindowBounds(handle, out PhysicalRect native, out PhysicalRect? visible, out bool dwmOk, out _))
                {
                    pending.Remove(handle);
                    continue;
                }

                if (i > 0
                    && results.TryGetValue(handle, out var prev)
                    && native == prev.NativeBounds
                    && visible == prev.VisibleBounds
                    && dwmOk == prev.DwmSucceeded)
                {
                    pending.Remove(handle);
                    continue;
                }

                results[handle] = (native, visible, dwmOk);
            }
        }

        return results;
    }

    private async Task<(UndoWindowOutcome Outcome, bool ShouldRetainSnapshot)> RestoreSnapshotAsync(
        WindowUndoSnapshot snapshot,
        IReadOnlyList<MonitorInfo> monitors,
        CancellationToken cancellationToken)
    {
        RawWindowRecord? current = platform.InspectWindow(snapshot.Identity.Handle);
        if (current is null || !current.IsValidHandle || !current.Identity.Matches(snapshot.Identity))
        {
            return (new UndoWindowOutcome(
                snapshot.Identity,
                PlacementStatus.Skipped,
                PlacementReasonCode.InvalidIdentity,
                "Window closed or identity changed; Undo skipped safely.",
                null), false);
        }

        if (!string.IsNullOrEmpty(snapshot.MonitorId)
            && !monitors.Any(m => string.Equals(m.Id, snapshot.MonitorId, StringComparison.OrdinalIgnoreCase)))
        {
            return (new UndoWindowOutcome(
                snapshot.Identity,
                PlacementStatus.Skipped,
                PlacementReasonCode.MonitorChanged,
                "Original monitor is no longer available; Undo skipped safely.",
                null), false);
        }

        if (!platform.IsWindowAlive(snapshot.Identity.Handle, options.LivenessTimeoutMs))
        {
            return (new UndoWindowOutcome(
                snapshot.Identity,
                PlacementStatus.Failed,
                PlacementReasonCode.Timeout,
                "Window did not respond during Undo.",
                null), true);
        }

        if (!platform.TrySetWindowPlacement(snapshot.Identity.Handle, snapshot.RawPlacement, out int error))
        {
            PlacementReasonCode reason = error == NativeConstants.ErrorAccessDenied
                ? PlacementReasonCode.AccessDenied
                : PlacementReasonCode.NativeError;
            return (new UndoWindowOutcome(
                snapshot.Identity,
                PlacementStatus.Failed,
                reason,
                "SetWindowPlacement failed during Undo.",
                error), reason != PlacementReasonCode.AccessDenied);
        }

        try
        {
            (PhysicalRect actualNative, PhysicalRect? actualVisible, bool dwmOk) =
                await ReadSettledBoundsAsync(snapshot.Identity.Handle, cancellationToken).ConfigureAwait(false);

            RawWindowRecord? after = platform.InspectWindow(snapshot.Identity.Handle);
            if (after is null || !after.IsValidHandle)
            {
                return (new UndoWindowOutcome(
                    snapshot.Identity,
                    PlacementStatus.Skipped,
                    PlacementReasonCode.InvalidIdentity,
                    "Window closed before Undo verification completed.",
                    null), false);
            }

            if (snapshot.PreVisualState == WindowVisualState.Maximized)
            {
                if (after.IsZoomed)
                {
                    return (new UndoWindowOutcome(
                        snapshot.Identity,
                        PlacementStatus.ExactSuccess,
                        PlacementReasonCode.None,
                        "Maximized window state restored.",
                        null), false);
                }

                return (new UndoWindowOutcome(
                    snapshot.Identity,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.UnsupportedState,
                    "Window restored placement without returning to maximized state.",
                    null), false);
            }

            if (dwmOk && snapshot.PreVisibleBounds is PhysicalRect expectedVisible && actualVisible is PhysicalRect restoredVisible)
            {
                int deviation = expectedVisible.MaxEdgeDeviation(restoredVisible);
                if (deviation <= options.MaxVisibleDeviationPx)
                {
                    return (new UndoWindowOutcome(
                        snapshot.Identity,
                        PlacementStatus.ExactSuccess,
                        PlacementReasonCode.None,
                        "Window placement restored.",
                        null), false);
                }

                return (new UndoWindowOutcome(
                    snapshot.Identity,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.SizeConstraint,
                    $"Restored visible bounds deviated by {deviation}px.",
                    null), false);
            }

            if (snapshot.PreNativeBounds.IsValid && actualNative.IsValid)
            {
                int nativeDeviation = snapshot.PreNativeBounds.MaxEdgeDeviation(actualNative);
                if (nativeDeviation <= options.MaxVisibleDeviationPx)
                {
                    return (new UndoWindowOutcome(
                        snapshot.Identity,
                        PlacementStatus.ExactSuccess,
                        PlacementReasonCode.None,
                        "Window native bounds restored.",
                        null), false);
                }

                return (new UndoWindowOutcome(
                    snapshot.Identity,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.SizeConstraint,
                    $"Restored bounds deviated by {nativeDeviation}px.",
                    null), false);
            }
        }
        catch (OperationCanceledException)
        {
            return (new UndoWindowOutcome(
                snapshot.Identity,
                PlacementStatus.PartialOrDegraded,
                PlacementReasonCode.Cancelled,
                "Undo placement was issued, but verification was cancelled.",
                null), false);
        }

        return (new UndoWindowOutcome(
            snapshot.Identity,
            PlacementStatus.PartialOrDegraded,
            PlacementReasonCode.DwmUnavailable,
            "Undo executed without verified geometry readback.",
            null), false);
    }

    private bool IsWindowIdentityIntact(WindowIdentity expected) =>
        platform.VerifyWindowIdentity(expected);

    private MonitorInfo? ResolveTargetMonitor(WindowPlacementRequest request, IReadOnlyList<MonitorInfo> monitors)
    {
        if (!string.IsNullOrWhiteSpace(request.TargetMonitorId))
        {
            return monitors.FirstOrDefault(m =>
                string.Equals(m.Id, request.TargetMonitorId, StringComparison.OrdinalIgnoreCase));
        }

        return platform.GetMonitorForRect(request.TargetVisibleBounds);
    }

    private async Task<(PhysicalRect NativeBounds, PhysicalRect? VisibleBounds, bool DwmSucceeded)> ReadSettledBoundsAsync(
        long handle,
        CancellationToken cancellationToken)
    {
        PhysicalRect lastNative = default;
        PhysicalRect? lastVisible = null;
        bool lastDwm = false;

        int checks = Math.Max(1, options.MaxSettleChecks);
        for (int i = 0; i < checks; i++)
        {
            if (options.SettleDelayMs > 0)
                await Task.Delay(options.SettleDelayMs, cancellationToken).ConfigureAwait(false);

            if (!platform.TryGetWindowBounds(handle, out PhysicalRect native, out PhysicalRect? visible, out bool dwmOk, out _))
                break;

            if (i > 0 && native == lastNative && visible == lastVisible && dwmOk == lastDwm)
                return (native, visible, dwmOk);

            lastNative = native;
            lastVisible = visible;
            lastDwm = dwmOk;
        }

        return (lastNative, lastVisible, lastDwm);
    }

    private static PlacementReasonCode MapSkipReason(WindowSkipReason reason) =>
        reason switch
        {
            WindowSkipReason.InvalidHandle => PlacementReasonCode.InvalidIdentity,
            WindowSkipReason.AccessDenied => PlacementReasonCode.AccessDenied,
            WindowSkipReason.ZeroOrInvalidBounds => PlacementReasonCode.InvalidGeometry,
            _ => PlacementReasonCode.UnsupportedState
        };

    private static WindowPlacementOutcome CreateOutcome(
        Guid operationId,
        WindowPlacementRequest request,
        PlacementStatus status,
        PlacementReasonCode reasonCode,
        string message,
        PhysicalRect? actualVisibleBounds = null,
        PhysicalRect? actualNativeBounds = null,
        int? maxEdgeDeviationPx = null,
        MonitorInfo? targetMonitor = null,
        bool stateModified = false,
        bool appliedDpiCorrection = false,
        int? nativeErrorCode = null) =>
        new(
            operationId,
            request.Window,
            status,
            reasonCode,
            message,
            request.TargetVisibleBounds,
            actualVisibleBounds,
            actualNativeBounds,
            maxEdgeDeviationPx,
            targetMonitor?.Id ?? request.TargetMonitorId,
            targetMonitor?.Dpi,
            stateModified,
            appliedDpiCorrection,
            nativeErrorCode);
}
