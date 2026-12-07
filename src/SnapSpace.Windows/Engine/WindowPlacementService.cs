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
    private readonly SemaphoreSlim operationGate = new(1, 1);
    private volatile bool animationsEnabled;

    public WindowPlacementService(
        IWindowPlatform platform,
        WindowDiscoveryService? discoveryService = null,
        WindowPlacementOptions? options = null)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.discoveryService = discoveryService ?? new WindowDiscoveryService(platform);
        this.options = options ?? new WindowPlacementOptions();
        animationsEnabled = this.options.EnableAnimations;
        UndoHistory = new UndoHistory(this.options.MaxUndoDepth);
    }

    public UndoHistory UndoHistory { get; }

    public bool CanUndo => UndoHistory.CanUndo;

    public bool AnimationsEnabled
    {
        get => animationsEnabled;
        set => animationsEnabled = value;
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
            var outcomes = new List<WindowPlacementOutcome>(requests.Count);
            var undoSnapshots = new List<WindowUndoSnapshot>(requests.Count);
            bool recorded = false;

            try
            {
                foreach (WindowPlacementRequest request in requests)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        outcomes.Add(CreateOutcome(
                            operationId,
                            request,
                            PlacementStatus.Skipped,
                            PlacementReasonCode.Cancelled,
                            "Operation cancelled before processing this window."));
                        continue;
                    }

                    (WindowPlacementOutcome outcome, WindowUndoSnapshot? snapshot) =
                        await PlaceSingleAsync(operationId, request, monitors, cancellationToken).ConfigureAwait(false);

                    outcomes.Add(outcome);
                    if (outcome.StateModified && snapshot is not null)
                        undoSnapshots.Add(snapshot);
                }
            }
            finally
            {
                if (undoSnapshots.Count > 0)
                {
                    UndoHistory.Push(new UndoTransaction(operationId, DateTimeOffset.UtcNow, undoSnapshots));
                    recorded = true;
                }
            }

            return new BatchPlacementResult(operationId, outcomes, recorded);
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

            IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
            var outcomes = new List<UndoWindowOutcome>(transaction.Snapshots.Count);
            var recoverableRemaining = new List<WindowUndoSnapshot>();

            try
            {
                foreach (WindowUndoSnapshot snapshot in transaction.Snapshots)
                {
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

                    (UndoWindowOutcome outcome, bool shouldRetainSnapshot) =
                        await RestoreSnapshotAsync(snapshot, monitors, cancellationToken).ConfigureAwait(false);

                    outcomes.Add(outcome);
                    if (shouldRetainSnapshot)
                        recoverableRemaining.Add(snapshot);
                }
            }
            finally
            {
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

    private async Task<(WindowPlacementOutcome Outcome, WindowUndoSnapshot? Snapshot)> PlaceSingleAsync(
        Guid operationId,
        WindowPlacementRequest request,
        IReadOnlyList<MonitorInfo> monitors,
        CancellationToken cancellationToken)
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

        try
        {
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
                await WaitForWindowRestoredAsync(request.Window.Handle, cancellationToken).ConfigureAwait(false);

                if (!IsWindowIdentityIntact(request.Window))
                {
                    return (CreateOutcome(
                        operationId,
                        request,
                        PlacementStatus.Skipped,
                        PlacementReasonCode.InvalidIdentity,
                        "Window closed or identity changed after restore.",
                        targetMonitor: targetMonitor,
                        stateModified: stateModified), snapshot);
                }
            }

            if (!platform.TryGetWindowBounds(
                    request.Window.Handle,
                    out PhysicalRect preNative,
                    out PhysicalRect? preVisible,
                    out bool dwmSucceeded,
                    out int boundsError))
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.Failed,
                    PlacementReasonCode.NativeError,
                    "Failed to read current window bounds.",
                    targetMonitor: targetMonitor,
                    stateModified: stateModified,
                    nativeErrorCode: boundsError), stateModified ? snapshot : null);
            }

            FrameOffsets initialOffsets = dwmSucceeded && preVisible is PhysicalRect vis && vis.IsValid
                ? FrameOffsets.FromBounds(preNative, vis)
                : FrameOffsets.Zero;

            PhysicalRect effectiveTarget = request.TargetVisibleBounds;
            if (!candidate.IsResizable && request.AllowMoveNonResizable)
            {
                int width = Math.Min(preVisible?.Width ?? preNative.Width, request.TargetVisibleBounds.Width);
                int height = Math.Min(preVisible?.Height ?? preNative.Height, request.TargetVisibleBounds.Height);
                if (!PhysicalRect.TryFromLocationAndSize(
                        request.TargetVisibleBounds.Left,
                        request.TargetVisibleBounds.Top,
                        width,
                        height,
                        out effectiveTarget))
                {
                    return (CreateOutcome(
                        operationId,
                        request,
                        PlacementStatus.Failed,
                        PlacementReasonCode.InvalidGeometry,
                        "Could not compute valid non-resizable target bounds.",
                        targetMonitor: targetMonitor,
                        stateModified: stateModified), stateModified ? snapshot : null);
                }
            }

            if (!initialOffsets.TryToNativeTarget(effectiveTarget, out PhysicalRect nativeTarget))
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.Failed,
                    PlacementReasonCode.InvalidGeometry,
                    "Compensated native target rectangle overflowed or became invalid.",
                    targetMonitor: targetMonitor,
                    stateModified: stateModified), stateModified ? snapshot : null);
            }

            if (animationsEnabled
                && platform.IsSystemAnimationEnabled()
                && candidate.IsResizable
                && candidate.VisualState == WindowVisualState.Normal
                && string.Equals(current.MonitorId, targetMonitor.Id, StringComparison.OrdinalIgnoreCase)
                && preNative.IsValid
                && preNative != nativeTarget)
            {
                bool movedDuringAnimation = await AnimateTransitionAsync(
                    request.Window,
                    preNative,
                    nativeTarget,
                    cancellationToken).ConfigureAwait(false);
                stateModified |= movedDuringAnimation;

                if (cancellationToken.IsCancellationRequested)
                {
                    return (CreateOutcome(
                        operationId,
                        request,
                        PlacementStatus.Skipped,
                        PlacementReasonCode.Cancelled,
                        "Operation cancelled during transition.",
                        targetMonitor: targetMonitor,
                        stateModified: stateModified), stateModified ? snapshot : null);
                }
            }

            if (!IsWindowIdentityIntact(request.Window))
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.Skipped,
                    PlacementReasonCode.InvalidIdentity,
                    "Window closed or identity changed before placement.",
                    targetMonitor: targetMonitor,
                    stateModified: stateModified), stateModified ? snapshot : null);
            }

            if (!platform.TrySetWindowPos(request.Window.Handle, nativeTarget, PlacementFlags, out int setPosError))
            {
                if (!stateModified
                    && platform.TryGetWindowBounds(request.Window.Handle, out PhysicalRect checkNative, out _, out _, out _)
                    && checkNative != preNative)
                {
                    stateModified = true;
                }

                PlacementReasonCode reason = setPosError == NativeConstants.ErrorAccessDenied
                    ? PlacementReasonCode.AccessDenied
                    : PlacementReasonCode.NativeError;
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.Failed,
                    reason,
                    "SetWindowPos failed.",
                    targetMonitor: targetMonitor,
                    stateModified: stateModified,
                    nativeErrorCode: setPosError), stateModified ? snapshot : null);
            }

            stateModified = true;
            (PhysicalRect actualNative, PhysicalRect? actualVisible, bool postDwmOk) =
                await ReadSettledBoundsAsync(request.Window.Handle, cancellationToken).ConfigureAwait(false);

            bool appliedDpiCorrection = false;
            if (postDwmOk && actualVisible is PhysicalRect settledVisible && settledVisible.IsValid)
            {
                FrameOffsets updatedOffsets = FrameOffsets.FromBounds(actualNative, settledVisible);
                int currentDeviation = effectiveTarget.MaxEdgeDeviation(settledVisible);

                if (updatedOffsets != initialOffsets
                    && currentDeviation > options.MaxVisibleDeviationPx
                    && updatedOffsets.TryToNativeTarget(effectiveTarget, out PhysicalRect correctedNative)
                    && IsWindowIdentityIntact(request.Window))
                {
                    if (platform.TrySetWindowPos(request.Window.Handle, correctedNative, PlacementFlags, out _))
                    {
                        appliedDpiCorrection = true;
                        (actualNative, actualVisible, postDwmOk) =
                            await ReadSettledBoundsAsync(request.Window.Handle, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            if (!dwmSucceeded || !postDwmOk || actualVisible is null || !actualVisible.Value.IsValid)
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.PartialOrDegraded,
                    PlacementReasonCode.DwmUnavailable,
                    "Placement executed without verified DWM extended frame bounds.",
                    actualVisibleBounds: actualVisible,
                    actualNativeBounds: actualNative,
                    targetMonitor: targetMonitor,
                    stateModified: true,
                    appliedDpiCorrection: appliedDpiCorrection), snapshot);
            }

            int deviation = effectiveTarget.MaxEdgeDeviation(actualVisible.Value);
            if (deviation <= options.MaxVisibleDeviationPx && candidate.IsResizable)
            {
                return (CreateOutcome(
                    operationId,
                    request,
                    PlacementStatus.ExactSuccess,
                    PlacementReasonCode.None,
                    "Window placed within visible-edge tolerance.",
                    actualVisibleBounds: actualVisible.Value,
                    actualNativeBounds: actualNative,
                    maxEdgeDeviationPx: deviation,
                    targetMonitor: targetMonitor,
                    stateModified: true,
                    appliedDpiCorrection: appliedDpiCorrection), snapshot);
            }

            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.PartialOrDegraded,
                PlacementReasonCode.SizeConstraint,
                candidate.IsResizable
                    ? $"Actual visible bounds deviated by {deviation}px (window size or position constraint)."
                    : "Non-resizable window moved without resizing.",
                actualVisibleBounds: actualVisible.Value,
                actualNativeBounds: actualNative,
                maxEdgeDeviationPx: deviation,
                targetMonitor: targetMonitor,
                stateModified: true,
                appliedDpiCorrection: appliedDpiCorrection), snapshot);
        }
        catch (OperationCanceledException)
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Skipped,
                PlacementReasonCode.Cancelled,
                "Operation cancelled.",
                targetMonitor: targetMonitor,
                stateModified: stateModified), stateModified ? snapshot : null);
        }
        catch (Exception ex)
        {
            return (CreateOutcome(
                operationId,
                request,
                PlacementStatus.Failed,
                PlacementReasonCode.NativeError,
                $"Unexpected placement error: {ex.Message}",
                targetMonitor: targetMonitor,
                stateModified: stateModified), stateModified ? snapshot : null);
        }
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

    private bool IsWindowIdentityIntact(WindowIdentity expected)
    {
        RawWindowRecord? current = platform.InspectWindow(expected.Handle);
        return current is not null && current.IsValidHandle && current.Identity.Matches(expected);
    }

    private MonitorInfo? ResolveTargetMonitor(WindowPlacementRequest request, IReadOnlyList<MonitorInfo> monitors)
    {
        if (!string.IsNullOrWhiteSpace(request.TargetMonitorId))
        {
            return monitors.FirstOrDefault(m =>
                string.Equals(m.Id, request.TargetMonitorId, StringComparison.OrdinalIgnoreCase));
        }

        return platform.GetMonitorForRect(request.TargetVisibleBounds);
    }

    private async Task WaitForWindowRestoredAsync(long handle, CancellationToken cancellationToken)
    {
        if (options.SettleDelayMs <= 0)
            return;

        int elapsed = 0;
        while (elapsed < options.RestoreTimeoutMs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RawWindowRecord? state = platform.InspectWindow(handle);
            if (state is null || !state.IsZoomed)
                return;

            int step = Math.Min(options.SettleDelayMs, options.RestoreTimeoutMs - elapsed);
            await Task.Delay(step, cancellationToken).ConfigureAwait(false);
            elapsed += step;
        }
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

    private async Task<bool> AnimateTransitionAsync(
        WindowIdentity expectedWindow,
        PhysicalRect startRect,
        PhysicalRect endRect,
        CancellationToken cancellationToken)
    {
        const int steps = 6;
        int totalMs = Math.Clamp(options.AnimationDurationMs, 120, 180);
        int stepDelayMs = Math.Max(12, totalMs / steps);
        long startTick = Environment.TickCount64;
        bool anyMoved = false;

        for (int i = 1; i < steps; i++)
        {
            if (cancellationToken.IsCancellationRequested || Environment.TickCount64 - startTick >= totalMs)
                return anyMoved;

            if (!IsWindowIdentityIntact(expectedWindow))
                return anyMoved;

            double t = (double)i / steps;
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);

            int left = startRect.Left + (int)Math.Round((endRect.Left - startRect.Left) * eased);
            int top = startRect.Top + (int)Math.Round((endRect.Top - startRect.Top) * eased);
            int right = startRect.Right + (int)Math.Round((endRect.Right - startRect.Right) * eased);
            int bottom = startRect.Bottom + (int)Math.Round((endRect.Bottom - startRect.Bottom) * eased);

            if (PhysicalRect.TryFromLocationAndSize(left, top, right - left, bottom - top, out PhysicalRect frameRect))
            {
                if (!platform.TrySetWindowPos(expectedWindow.Handle, frameRect, PlacementFlags, out _))
                    return anyMoved;
                anyMoved = true;
            }

            try
            {
                await Task.Delay(stepDelayMs, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return anyMoved;
            }
        }

        return anyMoved;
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
