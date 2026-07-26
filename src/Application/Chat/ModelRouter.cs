namespace DesktopPet.Application.Chat;

public sealed class ModelRouter : IModelProvider
{
    private readonly ProviderSettingsService _settingsService;
    private readonly IReadOnlyDictionary<string, IRoutableModelProvider> _providers;

    public ModelRouter(
        ProviderSettingsService settingsService,
        IEnumerable<IRoutableModelProvider> providers)
    {
        _settingsService = settingsService
            ?? throw new ArgumentNullException(nameof(settingsService));
        ArgumentNullException.ThrowIfNull(providers);

        var providerMap = new Dictionary<string, IRoutableModelProvider>(
            StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (!providerMap.TryAdd(provider.ProviderId, provider))
            {
                throw new InvalidOperationException(
                    $"Duplicate model provider id: {provider.ProviderId}.");
            }
        }

        foreach (var providerId in new[]
                 {
                     ProviderIds.Mock,
                     ProviderIds.OpenAICompatible,
                     ProviderIds.Ollama,
                 })
        {
            if (!providerMap.ContainsKey(providerId))
            {
                throw new InvalidOperationException(
                    $"Required model provider is not registered: {providerId}.");
            }
        }

        _providers = providerMap;
    }

    public string ProviderId => _settingsService.Current.ActiveProviderId;

    public string SelectedModelId
    {
        get
        {
            var settings = _settingsService.Current;
            return settings.ActiveProviderId switch
            {
                ProviderIds.Mock => ResolveProvider(settings).SelectedModelId,
                ProviderIds.OpenAICompatible =>
                    NormalizeModelId(settings.OpenAICompatible.ModelId),
                ProviderIds.Ollama =>
                    NormalizeModelId(settings.Ollama.ModelId),
                _ => "none",
            };
        }
    }

    public async Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await ExecuteAsync(
                static (provider, token) =>
                    provider.CheckHealthAsync(token),
                requiresModel: false,
                cancellationToken);
        }
        catch (ModelProviderException exception)
        {
            return new ProviderHealth(false, exception.StatusCode);
        }
    }

    public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            static (provider, token) =>
                provider.ListModelsAsync(token),
            requiresModel: false,
            cancellationToken);
    }

    public Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ExecuteAsync(
            (provider, token) =>
                provider.GenerateAsync(request, token),
            requiresModel: true,
            cancellationToken);
    }

    private async Task<T> ExecuteAsync<T>(
        Func<IRoutableModelProvider, CancellationToken, Task<T>> operation,
        bool requiresModel,
        CancellationToken cancellationToken)
    {
        var settings = _settingsService.Current;
        EnsureRequestAllowed(settings, requiresModel);
        var provider = ResolveProvider(settings);

        using var timeoutCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);
        timeoutCancellation.CancelAfter(
            TimeSpan.FromSeconds(settings.RequestTimeoutSeconds));

        try
        {
            return await operation(
                provider,
                timeoutCancellation.Token);
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested &&
            timeoutCancellation.IsCancellationRequested)
        {
            throw new ModelProviderException(
                ProviderFailureKind.Timeout,
                "request_timeout");
        }
    }

    private static void EnsureRequestAllowed(
        ProviderSettings settings,
        bool requiresModel)
    {
        if (
            settings.ActiveProviderId == ProviderIds.OpenAICompatible &&
            !settings.CloudDataConsent
        )
        {
            throw new ModelProviderException(
                ProviderFailureKind.ConsentRequired,
                "cloud_consent_required");
        }

        if (!requiresModel || settings.ActiveProviderId == ProviderIds.Mock)
        {
            return;
        }

        var modelId = settings.ActiveProviderId switch
        {
            ProviderIds.OpenAICompatible =>
                settings.OpenAICompatible.ModelId,
            ProviderIds.Ollama => settings.Ollama.ModelId,
            _ => string.Empty,
        };
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new ModelProviderException(
                ProviderFailureKind.Configuration,
                "model_not_selected");
        }
    }

    private IRoutableModelProvider ResolveProvider(
        ProviderSettings settings)
    {
        if (
            !_providers.TryGetValue(
                settings.ActiveProviderId,
                out var provider)
        )
        {
            throw new ModelProviderException(
                ProviderFailureKind.Configuration,
                "provider_not_registered");
        }

        return provider;
    }

    private static string NormalizeModelId(string? modelId)
    {
        return string.IsNullOrWhiteSpace(modelId)
            ? "none"
            : modelId.Trim();
    }
}
