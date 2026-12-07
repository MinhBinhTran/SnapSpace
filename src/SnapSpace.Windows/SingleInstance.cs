using System.Security.Principal;

namespace SnapSpace.Windows;

public sealed class SingleInstance : IDisposable
{
    private Mutex? mutex;
    private EventWaitHandle? activationEvent;
    private EventWaitHandle? shutdownEvent;
    private RegisteredWaitHandle? registeredActivationWait;
    private RegisteredWaitHandle? registeredShutdownWait;

    private SingleInstance(Mutex mutex, EventWaitHandle activationEvent, EventWaitHandle shutdownEvent)
    {
        this.mutex = mutex;
        this.activationEvent = activationEvent;
        this.shutdownEvent = shutdownEvent;

        registeredActivationWait = ThreadPool.RegisterWaitForSingleObject(
            activationEvent,
            OnActivationSignaled,
            state: null,
            millisecondsTimeOutInterval: -1,
            executeOnlyOnce: false);

        registeredShutdownWait = ThreadPool.RegisterWaitForSingleObject(
            shutdownEvent,
            OnShutdownSignaled,
            state: null,
            millisecondsTimeOutInterval: -1,
            executeOnlyOnce: false);
    }

    public event EventHandler? ActivationRequested;
    public event EventHandler? ShutdownRequested;

    /// <summary>Acquire and dispose the lease on the same thread.</summary>
    public static SingleInstance? TryAcquire(string applicationId)
    {
        (string mutexName, string activateName, string shutdownName) = BuildNames(applicationId);

        var mutex = new Mutex(false, mutexName);
        try
        {
            bool acquired = false;
            try
            {
                acquired = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                // Windows transfers ownership to the waiter after the previous owner exits.
                acquired = true;
            }

            if (acquired)
            {
                var activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, activateName);
                var shutdownEvent = new EventWaitHandle(false, EventResetMode.AutoReset, shutdownName);
                return new SingleInstance(mutex, activationEvent, shutdownEvent);
            }

            SignalEvent(activateName);
        }
        catch
        {
            mutex.Dispose();
            throw;
        }

        mutex.Dispose();
        return null;
    }

    public static bool TrySignalShutdown(string applicationId)
    {
        (_, _, string shutdownName) = BuildNames(applicationId);
        return SignalEvent(shutdownName);
    }

    public void Dispose()
    {
        if (mutex is null)
            return;

        registeredActivationWait?.Unregister(null);
        registeredActivationWait = null;

        registeredShutdownWait?.Unregister(null);
        registeredShutdownWait = null;

        activationEvent?.Dispose();
        activationEvent = null;

        shutdownEvent?.Dispose();
        shutdownEvent = null;

        mutex.ReleaseMutex();
        mutex.Dispose();
        mutex = null;
    }

    private void OnActivationSignaled(object? state, bool timedOut)
    {
        if (!timedOut)
            ActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnShutdownSignaled(object? state, bool timedOut)
    {
        if (!timedOut)
            ShutdownRequested?.Invoke(this, EventArgs.Empty);
    }

    private static (string MutexName, string ActivateName, string ShutdownName) BuildNames(string applicationId)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User ?? throw new InvalidOperationException("The current user has no Windows SID.");
        return (
            $@"Local\{applicationId}.{userSid}",
            $@"Local\{applicationId}.{userSid}.Activate",
            $@"Local\{applicationId}.{userSid}.Shutdown");
    }

    private static bool SignalEvent(string eventName)
    {
        try
        {
            using var existing = EventWaitHandle.OpenExisting(eventName);
            return existing.Set();
        }
        catch
        {
            return false;
        }
    }
}
