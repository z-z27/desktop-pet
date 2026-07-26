using DesktopPet.Application.Chat;
using DesktopPet.Domain.Behaviors;
using Xunit;

namespace DesktopPet.Tests;

public sealed class ChatServiceTests
{
    [Fact]
    public async Task SuccessfulTurnAddsUserAndAssistantMessages()
    {
        var provider = StubProvider.Returning(
            """{"version":"1.0","reply":"你好！","emotion":"happy","behavior_intent":"talk"}""");
        var service = new ChatService(provider, new PetResponseParser());

        var result = await service.SendAsync("  你好  ", CancellationToken.None);

        Assert.Equal("你好", result.UserMessage.Content);
        Assert.Equal("你好！", result.AssistantMessage.Content);
        Assert.Equal(PetBehavior.Talk, result.Response.Behavior);
        Assert.False(result.UsedFallback);
        Assert.Equal(
            [ChatMessageRole.User, ChatMessageRole.Assistant],
            service.Messages.Select(message => message.Role));
        Assert.False(service.IsGenerating);
    }

    [Fact]
    public async Task CancellationDoesNotCreateAnAssistantMessage()
    {
        var provider = new BlockingProvider();
        var service = new ChatService(provider, new PetResponseParser());
        using var cancellation = new CancellationTokenSource();

        var send = service.SendAsync("取消测试", cancellation.Token);
        await provider.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send);
        Assert.Single(service.Messages);
        Assert.Equal(ChatMessageRole.User, service.Messages[0].Role);
        Assert.False(service.IsGenerating);
    }

    [Fact]
    public async Task ConcurrentGenerationIsRejectedWithoutCancellingTheFirst()
    {
        var provider = new BlockingProvider();
        var service = new ChatService(provider, new PetResponseParser());
        using var cancellation = new CancellationTokenSource();

        var first = service.SendAsync("第一个请求", cancellation.Token);
        await provider.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ChatBusyException>(
            () => service.SendAsync("第二个请求", CancellationToken.None));

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
    }

    [Fact]
    public async Task ProviderFailureIsMappedToASanitizedException()
    {
        var service = new ChatService(
            StubProvider.Throwing(
                new InvalidOperationException("raw provider detail")),
            new PetResponseParser());

        var exception = await Assert.ThrowsAsync<ChatGenerationException>(
            () => service.SendAsync("测试错误", CancellationToken.None));

        Assert.DoesNotContain("raw provider detail", exception.Message);
        Assert.Single(service.Messages);
        Assert.False(service.IsGenerating);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyInputIsRejectedBeforeCallingProvider(string input)
    {
        var provider = StubProvider.Returning("unused");
        var service = new ChatService(provider, new PetResponseParser());

        await Assert.ThrowsAsync<ChatInputException>(
            () => service.SendAsync(input, CancellationToken.None));

        Assert.Equal(0, provider.GenerateCallCount);
        Assert.Empty(service.Messages);
    }

    [Fact]
    public async Task InputAndHistoryAreBounded()
    {
        var provider = StubProvider.Returning("ok");
        var service = new ChatService(provider, new PetResponseParser());

        await Assert.ThrowsAsync<ChatInputException>(
            () => service.SendAsync(
                new string('x', ChatService.MaximumInputLength + 1),
                CancellationToken.None));

        for (var index = 0; index < 25; index++)
        {
            await service.SendAsync($"message-{index}", CancellationToken.None);
        }

        Assert.Equal(ChatService.MaximumHistoryMessages, service.Messages.Count);
        Assert.InRange(
            provider.MaximumObservedHistoryCount,
            0,
            ChatService.ProviderHistoryMessages);
    }

    [Fact]
    public async Task ClearIsBlockedDuringGenerationAndWorksWhenIdle()
    {
        var provider = new BlockingProvider();
        var service = new ChatService(provider, new PetResponseParser());
        using var cancellation = new CancellationTokenSource();

        var send = service.SendAsync("等待", cancellation.Token);
        await provider.Started.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);

        Assert.False(service.TryClear());

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send);
        Assert.True(service.TryClear());
        Assert.Empty(service.Messages);
    }

    private sealed class BlockingProvider : IModelProvider
    {
        public string ProviderId => "blocking";

        public string SelectedModelId => "blocking";

        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ProviderHealth> CheckHealthAsync(
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ProviderHealth(true, "ready"));
        }

        public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
            CancellationToken cancellationToken)
        {
            IReadOnlyList<ModelInfo> models =
                [new ModelInfo("blocking", "Blocking")];
            return Task.FromResult(models);
        }

        public async Task<ModelResponse> GenerateAsync(
            ModelRequest request,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException(
                "The blocking provider completed unexpectedly.");
        }
    }

    private sealed class StubProvider : IModelProvider
    {
        private readonly Func<ModelRequest, CancellationToken, Task<ModelResponse>>
            _generate;

        private StubProvider(
            Func<ModelRequest, CancellationToken, Task<ModelResponse>> generate)
        {
            _generate = generate;
        }

        public string ProviderId => "stub";

        public string SelectedModelId => "stub";

        public int GenerateCallCount { get; private set; }

        public int MaximumObservedHistoryCount { get; private set; }

        public static StubProvider Returning(string response)
        {
            return new StubProvider(
                (_, _) => Task.FromResult(new ModelResponse(response)));
        }

        public static StubProvider Throwing(Exception exception)
        {
            return new StubProvider((_, _) => Task.FromException<ModelResponse>(
                exception));
        }

        public Task<ProviderHealth> CheckHealthAsync(
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ProviderHealth(true, "ready"));
        }

        public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
            CancellationToken cancellationToken)
        {
            IReadOnlyList<ModelInfo> models =
                [new ModelInfo("stub", "Stub")];
            return Task.FromResult(models);
        }

        public Task<ModelResponse> GenerateAsync(
            ModelRequest request,
            CancellationToken cancellationToken)
        {
            GenerateCallCount++;
            MaximumObservedHistoryCount = Math.Max(
                MaximumObservedHistoryCount,
                request.History.Count);
            return _generate(request, cancellationToken);
        }
    }
}
