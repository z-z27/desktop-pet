using DesktopPet.Infrastructure.Security;
using Xunit;

namespace DesktopPet.Tests;

public sealed class WindowsCredentialStoreTests
{
    [Fact]
    public void TemporaryGenericCredentialRoundTripsAndIsDeleted()
    {
        Assert.True(OperatingSystem.IsWindows());
        var store = new WindowsCredentialStore();
        var target =
            $"DesktopPet/Tests/{Guid.NewGuid():N}";
        var secret =
            $"temporary-test-value-{Guid.NewGuid():N}";

        try
        {
            Assert.False(store.Contains(target));

            store.Write(target, secret);

            Assert.True(store.Contains(target));
            Assert.Equal(secret, store.Read(target));
            Assert.True(store.Delete(target));
            Assert.False(store.Contains(target));
            Assert.Null(store.Read(target));
        }
        finally
        {
            _ = store.Delete(target);
        }
    }
}
