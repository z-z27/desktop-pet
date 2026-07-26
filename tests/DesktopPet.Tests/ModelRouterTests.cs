using DesktopPet.Application.Chat;
using DesktopPet.Infrastructure.Configuration;
using Xunit;

namespace DesktopPet.Tests;

public sealed class ModelRouterTests
{
    [Fact]
    public async Task OfflineDefaultRoutesOnlyToMock()
    {
        var fixture = RouterFixture.Create(
            ProviderSettings.CreateDefault());

        var response = await fixture.Router.GenerateAsync(
            new ModelRequest("你好", []),
            CancellationToken.None);

        Assert.Equal("mock response", response.Content);
        Assert.Equal(1, fixture.Mock.GenerateCalls);
        Assert.Equal(0, fixture.Ollama.GenerateCalls);
        Assert.Equal(0, fixture.OpenAI.GenerateCalls);
        Assert.Equal(ProviderIds.Mock, fixture.Router.ProviderId);
        Assert.Equal("mock-model", fixture.Router.SelectedModelId);
    }

    [Fact]
    public async Task ExplicitOllamaSelectionRoutesWithoutFallback()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.Ollama,
                Ollama = defaults.Ollama with
                {
                    ModelId = "qwen3.5:9b",
                },
            });

        var response = await fixture.Router.GenerateAsync(
            new ModelRequest("你好", []),
            CancellationToken.None);

        Assert.Equal("ollama response", response.Content);
        Assert.Equal(0, fixture.Mock.GenerateCalls);
        Assert.Equal(1, fixture.Ollama.GenerateCalls);
        Assert.Equal("qwen3.5:9b", fixture.Router.SelectedModelId);
    }

    [Fact]
    public async Task CloudProviderCannotBeContactedWithoutConsent()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.OpenAICompatible,
                CloudDataConsent = false,
                OpenAICompatible = defaults.OpenAICompatible with
                {
                    ModelId = "cloud-model",
                },
            });

        var health = await fixture.Router.CheckHealthAsync(
            CancellationToken.None);
        var exception = await Assert.ThrowsAsync<ModelProviderException>(
            () => fixture.Router.GenerateAsync(
                new ModelRequest("不得发送", []),
                CancellationToken.None));

        Assert.False(health.IsAvailable);
        Assert.Equal("cloud_consent_required", health.StatusCode);
        Assert.Equal(
            ProviderFailureKind.ConsentRequired,
            exception.FailureKind);
        Assert.Equal(0, fixture.OpenAI.HealthCalls);
        Assert.Equal(0, fixture.OpenAI.GenerateCalls);
        Assert.Equal(0, fixture.Mock.GenerateCalls);
    }

    [Fact]
    public async Task GenerationFailureNeverFallsBackToMock()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.Ollama,
                Ollama = defaults.Ollama with
                {
                    ModelId = "qwen3.5:9b",
                },
            });
        fixture.Ollama.GenerationException =
            new ModelProviderException(
                ProviderFailureKind.Unavailable,
                "provider_unreachable");

        var exception = await Assert.ThrowsAsync<ModelProviderException>(
            () => fixture.Router.GenerateAsync(
                new ModelRequest("你好", []),
                CancellationToken.None));

        Assert.Equal("provider_unreachable", exception.StatusCode);
        Assert.Equal(1, fixture.Ollama.GenerateCalls);
        Assert.Equal(0, fixture.Mock.GenerateCalls);
    }

    [Fact]
    public async Task RealProviderRequiresAnExplicitModel()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.Ollama,
            });

        var exception = await Assert.ThrowsAsync<ModelProviderException>(
            () => fixture.Router.GenerateAsync(
                new ModelRequest("你好", []),
                CancellationToken.None));

        Assert.Equal(
            ProviderFailureKind.Configuration,
            exception.FailureKind);
        Assert.Equal("model_not_selected", exception.StatusCode);
        Assert.Equal(0, fixture.Ollama.GenerateCalls);
    }

    [Fact]
    public async Task CallerCancellationIsNotConvertedToTimeout()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.Ollama,
                Ollama = defaults.Ollama with
                {
                    ModelId = "qwen3.5:9b",
                },
            });
        fixture.Ollama.BlockGeneration = true;
        using var cancellation = new CancellationTokenSource();

        var request = fixture.Router.GenerateAsync(
            new ModelRequest("取消", []),
            cancellation.Token);
        await fixture.Ollama.GenerationStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => request);
    }

    [Fact]
    public async Task RouterTimeoutIsMappedWithoutTryingAnotherProvider()
    {
        var defaults = ProviderSettings.CreateDefault();
        var fixture = RouterFixture.Create(
            defaults with
            {
                ActiveProviderId = ProviderIds.Ollama,
                RequestTimeoutSeconds =
                    ProviderSettings.MinimumTimeoutSeconds,
                Ollama = defaults.Ollama with
                {
                    ModelId = "qwen3.5:9b",
                },
            });
        fixture.Ollama.BlockGeneration = true;

        var exception = await Assert.ThrowsAsync<ModelProviderException>(
            () => fixture.Router.GenerateAsync(
                new ModelRequest("等待超时", []),
                CancellationToken.None));

        Assert.Equal(
            ProviderFailureKind.Timeout,
            exception.FailureKind);
        Assert.Equal("request_timeout", exception.StatusCode);
        Assert.Equal(1, fixture.Ollama.GenerateCalls);
        Assert.Equal(0, fixture.Mock.GenerateCalls);
    }

    private sealed record RouterFixture(
        ModelRouter Router,
        StubProvider Mock,
        StubProvider OpenAI,
        StubProvider Ollama)
    {
        public static RouterFixture Create(ProviderSettings settings)
        {
            var service = new ProviderSettingsService(
                new InMemoryProviderSettingsStore(settings));
            var mock = new StubProvider(
                ProviderIds.Mock,
                "mock-model",
                "mock response");
            var openAI = new StubProvider(
                ProviderIds.OpenAICompatible,
                "cloud-model",
                "cloud response");
            var ollama = new StubProvider(
                ProviderIds.Ollama,
                "qwen3.5:9b",
                "ollama response");
            var router = new ModelRouter(
                service,
                [mock, openAI, ollama]);
            return new RouterFixture(
                router,
                mock,
                openAI,
                ollama);
        }
    }

    private sealed class StubProvider(
        string providerId,
        string selectedModelId,
        string response) : IRoutableModelProvider
    {
        public string ProviderId { get; } = providerId;

        public string SelectedModelId { get; } = selectedModelId;

        public int HealthCalls { get; private set; }

        public int GenerateCalls { get; private set; }

        public Exception? GenerationException { get; set; }

        public bool BlockGeneration { get; set; }

        public TaskCompletionSource GenerationStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ProviderHealth> CheckHealthAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HealthCalls++;
            return Task.FromResult(
                new ProviderHealth(true, "ready"));
        }

        public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ModelInfo> models =
                [new ModelInfo(SelectedModelId, SelectedModelId)];
            return Task.FromResult(models);
        }

        public async Task<ModelResponse> GenerateAsync(
            ModelRequest request,
            CancellationToken cancellationToken)
        {
            GenerateCalls++;
            GenerationStarted.TrySetResult();
            if (GenerationException is not null)
            {
                throw GenerationException;
            }

            if (BlockGeneration)
            {
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
            }

            return new ModelResponse(response);
        }
    }
}
