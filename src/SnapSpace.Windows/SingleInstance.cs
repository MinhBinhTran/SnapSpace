using System.Security.Principal;

namespace SnapSpace.Windows;

public sealed class SingleInstance : IDisposable
{
    private Mutex? mutex;

    private SingleInstance(Mutex mutex)
    {
        this.mutex = mutex;
    }

    /// <summary>Acquire and dispose the lease on the same thread.</summary>
    public static SingleInstance? TryAcquire(string applicationId)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User ?? throw new InvalidOperationException("The current user has no Windows SID.");
        var mutex = new Mutex(false, $@"Local\{applicationId}.{userSid}");

        try
        {
            try
            {
                if (mutex.WaitOne(0))
                    return new SingleInstance(mutex);
            }
            catch (AbandonedMutexException)
            {
                // Windows transfers ownership to the waiter after the previous owner exits.
                return new SingleInstance(mutex);
            }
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

        mutex.ReleaseMutex();
        mutex.Dispose();
        mutex = null;
    }
}
