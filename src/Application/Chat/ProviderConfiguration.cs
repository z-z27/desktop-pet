namespace DesktopPet.Application.Chat;

public static class ProviderIds
{
    public const string Mock = "mock";
    public const string OpenAICompatible = "openai-compatible";
    public const string Ollama = "ollama";

    public static bool IsKnown(string? providerId)
    {
        return providerId is Mock or OpenAICompatible or Ollama;
    }
}

public sealed record ProviderEndpointSettings
{
    public string BaseUrl { get; init; } = string.Empty;

    public string ModelId { get; init; } = string.Empty;

    public string CredentialReference { get; init; } = string.Empty;
}

public sealed record ProviderSettings
{
    public const int CurrentSchemaVersion = 1;
    public const int MinimumTimeoutSeconds = 5;
    public const int MaximumTimeoutSeconds = 300;
    public const int DefaultTimeoutSeconds = 60;
    public const string OpenAICredentialReference =
        "DesktopPet/OpenAICompatible/default";

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public string ActiveProviderId { get; init; } = ProviderIds.Mock;

    public int RequestTimeoutSeconds { get; init; } = DefaultTimeoutSeconds;

    public bool CloudDataConsent { get; init; }

    public ProviderEndpointSettings OpenAICompatible { get; init; } =
        CreateDefaultOpenAICompatible();

    public ProviderEndpointSettings Ollama { get; init; } =
        CreateDefaultOllama();

    public static ProviderSettings CreateDefault()
    {
        return new ProviderSettings();
    }

    private static ProviderEndpointSettings CreateDefaultOpenAICompatible()
    {
        return new ProviderEndpointSettings
        {
            BaseUrl = "https://api.deepseek.com",
            CredentialReference = OpenAICredentialReference,
        };
    }

    private static ProviderEndpointSettings CreateDefaultOllama()
    {
        return new ProviderEndpointSettings
        {
            BaseUrl = "http://127.0.0.1:11434",
        };
    }
}

public sealed class ProviderSettingsValidationException(string message)
    : ArgumentException(message);

public static class ProviderSettingsValidator
{
    private const int MaximumBaseUrlLength = 2_048;
    private const int MaximumModelIdLength = 200;

    public static ProviderSettings NormalizeAndValidate(
        ProviderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.SchemaVersion != ProviderSettings.CurrentSchemaVersion)
        {
            throw new ProviderSettingsValidationException(
                "The provider settings schema version is unsupported.");
        }

        var providerId = settings.ActiveProviderId?.Trim().ToLowerInvariant();
        if (!ProviderIds.IsKnown(providerId))
        {
            throw new ProviderSettingsValidationException(
                "The active provider is unsupported.");
        }

        if (
            settings.RequestTimeoutSeconds <
                ProviderSettings.MinimumTimeoutSeconds ||
            settings.RequestTimeoutSeconds >
                ProviderSettings.MaximumTimeoutSeconds
        )
        {
            throw new ProviderSettingsValidationException(
                $"The request timeout must be between " +
                $"{ProviderSettings.MinimumTimeoutSeconds} and " +
                $"{ProviderSettings.MaximumTimeoutSeconds} seconds.");
        }

        var openAI = NormalizeEndpoint(
            settings.OpenAICompatible,
            ProviderIds.OpenAICompatible);
        if (!string.Equals(
                openAI.CredentialReference,
                ProviderSettings.OpenAICredentialReference,
                StringComparison.Ordinal))
        {
            throw new ProviderSettingsValidationException(
                "The OpenAI-compatible credential reference is unsupported.");
        }

        var ollama = NormalizeEndpoint(
            settings.Ollama,
            ProviderIds.Ollama);

        return settings with
        {
            ActiveProviderId = providerId!,
            OpenAICompatible = openAI,
            Ollama = ollama,
        };
    }

    public static Uri ParseValidatedBaseUri(
        ProviderEndpointSettings endpoint,
        string providerId)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return ValidateBaseUri(endpoint.BaseUrl, providerId);
    }

    private static ProviderEndpointSettings NormalizeEndpoint(
        ProviderEndpointSettings? endpoint,
        string providerId)
    {
        if (endpoint is null)
        {
            throw new ProviderSettingsValidationException(
                $"The {providerId} endpoint settings are missing.");
        }

        var baseUri = ValidateBaseUri(endpoint.BaseUrl, providerId);
        var modelId = endpoint.ModelId?.Trim() ?? string.Empty;
        if (
            modelId.Length > MaximumModelIdLength ||
            modelId.Any(char.IsControl)
        )
        {
            throw new ProviderSettingsValidationException(
                "The selected model identifier is invalid.");
        }

        return endpoint with
        {
            BaseUrl = baseUri.AbsoluteUri.TrimEnd('/'),
            ModelId = modelId,
            CredentialReference =
                endpoint.CredentialReference?.Trim() ?? string.Empty,
        };
    }

    private static Uri ValidateBaseUri(
        string? value,
        string providerId)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (
            normalized.Length == 0 ||
            normalized.Length > MaximumBaseUrlLength ||
            !Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment)
        )
        {
            throw new ProviderSettingsValidationException(
                $"The {providerId} base URL is invalid.");
        }

        if (providerId == ProviderIds.Ollama && !uri.IsLoopback)
        {
            throw new ProviderSettingsValidationException(
                "M5 only permits a loopback Ollama endpoint.");
        }

        if (
            providerId == ProviderIds.OpenAICompatible &&
            !uri.IsLoopback &&
            uri.Scheme != Uri.UriSchemeHttps
        )
        {
            throw new ProviderSettingsValidationException(
                "A non-loopback OpenAI-compatible endpoint must use HTTPS.");
        }

        return uri;
    }
}

public interface IProviderSettingsStore
{
    ProviderSettings Load();

    void Save(ProviderSettings settings);
}

public interface IProviderCredentialStore
{
    bool Contains(string credentialReference);

    string? Read(string credentialReference);

    void Write(string credentialReference, string secret);

    bool Delete(string credentialReference);
}
