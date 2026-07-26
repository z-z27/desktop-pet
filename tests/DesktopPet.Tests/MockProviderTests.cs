using DesktopPet.Application.Chat;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using DesktopPet.Infrastructure.Chat;
using Xunit;

namespace DesktopPet.Tests;

public sealed class MockProviderTests
{
    [Fact]
    public async Task ProviderIsOfflineReadyAndListsOnlyItsMockModel()
    {
        var provider = new MockProvider();

        var health = await provider.CheckHealthAsync(CancellationToken.None);
        var models = await provider.ListModelsAsync(CancellationToken.None);

        Assert.True(health.IsAvailable);
        Assert.Equal("offline_ready", health.StatusCode);
        var model = Assert.Single(models);
        Assert.Equal(MockProvider.ModelId, model.Id);
    }

    [Fact]
    public async Task ProviderReturnsAValidContextualProtocolResponse()
    {
        var provider = new MockProvider();
        var response = await provider.GenerateAsync(
            new ModelRequest("我今天有点难过", []),
            CancellationToken.None);

        var parsed = new PetResponseParser().Parse(response.Content);

        Assert.False(parsed.UsedFallback);
        Assert.Equal(Mood.Concerned, parsed.Response.Emotion);
        Assert.Equal(PetBehavior.Comfort, parsed.Response.Behavior);
    }

    [Fact]
    public async Task ExplicitFallbackSampleReturnsSafePlainText()
    {
        var provider = new MockProvider();
        var response = await provider.GenerateAsync(
            new ModelRequest("测试非法响应", []),
            CancellationToken.None);

        var parsed = new PetResponseParser().Parse(response.Content);

        Assert.True(parsed.UsedFallback);
        Assert.Contains("纯文本降级回复", parsed.Response.Reply);
    }

    [Fact]
    public async Task SlowSampleHonorsCancellation()
    {
        var provider = new MockProvider();
        using var cancellation = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GenerateAsync(
                new ModelRequest("取消测试", []),
                cancellation.Token));
    }

    [Fact]
    public async Task ExplicitFailureSampleThrowsForSafeApplicationMapping()
    {
        var provider = new MockProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GenerateAsync(
                new ModelRequest("测试错误", []),
                CancellationToken.None));
    }

    [Fact]
    public async Task LongReplySampleExercisesBoundedBubbleLayout()
    {
        var provider = new MockProvider();

        var response = await provider.GenerateAsync(
            new ModelRequest("测试长回复", []),
            CancellationToken.None);
        var parsed = new PetResponseParser().Parse(response.Content);

        Assert.False(parsed.UsedFallback);
        Assert.True(parsed.Response.Reply.Length > 80);
        Assert.Equal(PetBehavior.Talk, parsed.Response.Behavior);
    }
}
