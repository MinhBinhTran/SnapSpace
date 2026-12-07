using System.Diagnostics;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Engine;

public interface IAnimationPacer
{
    long GetTimestamp();
    double GetElapsedMs(long startTimestamp);
    Task WaitAsync(double delayMs, CancellationToken cancellationToken);
}

public sealed record AnimationTelemetry(
    double DetectedRefreshRateHz,
    double BaseFrameIntervalMs,
    double EffectiveFrameIntervalMs,
    int AppliedFrames,
    int SkippedOverdueFrames,
    int CadenceStepDowns,
    bool FellBackToDirect,
    double TotalAnimationMs,
    IReadOnlyList<double> FrameIntervalsMs);

public sealed class HighResolutionAnimationPacer : IAnimationPacer
{
    private static readonly double TimestampToMs = 1000.0 / Stopwatch.Frequency;

    public static HighResolutionAnimationPacer Instance { get; } = new();

    public long GetTimestamp() => Stopwatch.GetTimestamp();

    public double GetElapsedMs(long startTimestamp) =>
        (Stopwatch.GetTimestamp() - startTimestamp) * TimestampToMs;

    public Task WaitAsync(double delayMs, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        if (delayMs <= 0.4)
            return Task.CompletedTask;

        IntPtr hTimer = NativeMethods.CreateWaitableTimerExW(
            IntPtr.Zero,
            null,
            NativeConstants.CreateWaitableTimerManualReset | NativeConstants.CreateWaitableTimerHighResolution,
            NativeConstants.TimerAllAccess);

        if (hTimer == IntPtr.Zero)
        {
            return Task.Delay(
                TimeSpan.FromMilliseconds(Math.Max(1.0, delayMs)),
                cancellationToken);
        }

        IntPtr hCancelEvent = cancellationToken.CanBeCanceled
            ? NativeMethods.CreateEventW(IntPtr.Zero, true, false, null)
            : IntPtr.Zero;

        return Task.Run(() =>
        {
            CancellationTokenRegistration registration = default;
            try
            {
                if (hCancelEvent != IntPtr.Zero)
                {
                    registration = cancellationToken.Register(static state =>
                    {
                        var ev = (IntPtr)state!;
                        NativeMethods.SetEvent(ev);
                    }, hCancelEvent);

                    if (cancellationToken.IsCancellationRequested)
                        return;
                }

                long dueTime100Ns = -(long)Math.Max(1000, Math.Round(delayMs * 10_000.0));
                if (!NativeMethods.SetWaitableTimer(hTimer, ref dueTime100Ns, 0, IntPtr.Zero, IntPtr.Zero, false))
                    return;

                uint timeoutMs = (uint)Math.Clamp(Math.Ceiling(delayMs + 50.0), 10, 5000);
                if (hCancelEvent != IntPtr.Zero)
                {
                    IntPtr[] handles = [hTimer, hCancelEvent];
                    _ = NativeMethods.WaitForMultipleObjects(2, handles, false, timeoutMs);
                }
                else
                {
                    IntPtr[] handles = [hTimer];
                    _ = NativeMethods.WaitForMultipleObjects(1, handles, false, timeoutMs);
                }
            }
            finally
            {
                registration.Dispose();
                NativeMethods.CancelWaitableTimer(hTimer);
                NativeMethods.CloseHandle(hTimer);
                if (hCancelEvent != IntPtr.Zero)
                    NativeMethods.CloseHandle(hCancelEvent);
            }
        }, CancellationToken.None);
    }
}
