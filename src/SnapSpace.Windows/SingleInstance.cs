using System.Security.Principal;

namespace SnapSpace.Windows;

public sealed class SingleInstance : IDisposable
{
    private Mutex? mutex;
    private EventWaitHandle? activationEvent;
    private RegisteredWaitHandle? registeredWait;

    private SingleInstance(Mutex mutex, EventWaitHandle activationEvent)
    {
        this.mutex = mutex;
        this.activationEvent = activationEvent;
        registeredWait = ThreadPool.RegisterWaitForSingleObject(
            activationEvent,
            OnActivationSignaled,
            state: null,
            millisecondsTimeOutInterval: -1,
            executeOnlyOnce: false);
    }

    public event EventHandler? ActivationRequested;

    /// <summary>Acquire and dispose the lease on the same thread.</summary>
    public static SingleInstance? TryAcquire(string applicationId)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User ?? throw new InvalidOperationException("The current user has no Windows SID.");
        string mutexName = $@"Local\{applicationId}.{userSid}";
        string eventName = $@"Local\{applicationId}.{userSid}.Activate";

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
                var activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
                return new SingleInstance(mutex, activationEvent);
            }

            SignalPrimaryInstance(eventName);
        }
        catch
        {
            mutex.Dispose();
            throw;
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (mutex is null)
            return;

        registeredWait?.Unregister(null);
        registeredWait = null;

        activationEvent?.Dispose();
        activationEvent = null;

        mutex.ReleaseMutex();
        mutex.Dispose();
        mutex = null;
    }

    private void OnActivationSignaled(object? state, bool timedOut)
    {
        if (!timedOut)
            ActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    private static void SignalPrimaryInstance(string eventName)
    {
        try
        {
            using var existing = EventWaitHandle.OpenExisting(eventName);
            existing.Set();
        }
        catch
        {
            // Primary instance may be starting up or shutting down; ignore safely.
        }
    }
}
