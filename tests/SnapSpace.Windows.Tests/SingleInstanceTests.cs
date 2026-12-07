using SnapSpace.Windows;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class SingleInstanceTests
{
    [Fact]
    public async Task RejectsConcurrentOwnerAndAllowsAcquisitionAfterRelease()
    {
        string applicationId = $"SnapSpace.Tests.{Guid.NewGuid():N}";

        var cancellationToken = TestContext.Current.CancellationToken;
        await Task.Run(() =>
        {
            using var owner = SingleInstance.TryAcquire(applicationId);
            Assert.NotNull(owner);

            bool contenderAcquired = Task.Factory.StartNew(() =>
            {
                using var contender = SingleInstance.TryAcquire(applicationId);
                return contender is not null;
            }, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .GetAwaiter().GetResult();

            Assert.False(contenderAcquired);
        }, cancellationToken);

        using var nextOwner = SingleInstance.TryAcquire(applicationId);
        Assert.NotNull(nextOwner);
    }
}
