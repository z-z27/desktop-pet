namespace DesktopPet.Application.Chat;

public sealed record ProviderHealth
{
    public ProviderHealth(bool isAvailable, string statusCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusCode);
        IsAvailable = isAvailable;
        StatusCode = statusCode;
    }

    public bool IsAvailable { get; }

    public string StatusCode { get; }
}

public sealed record ModelInfo
{
    public ModelInfo(string id, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        Id = id;
        DisplayName = displayName;
    }

    public string Id { get; }

    public string DisplayName { get; }
}

public sealed record ModelRequest
{
    public ModelRequest(
        string prompt,
        IReadOnlyList<ChatMessage> history,
        string? systemInstruction = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        ArgumentNullException.ThrowIfNull(history);

        Prompt = prompt;
        History = history.ToArray();
        SystemInstruction = string.IsNullOrWhiteSpace(systemInstruction)
            ? PetResponseProtocol.SystemInstruction
            : systemInstruction.Trim();
    }

    public string Prompt { get; }

    public IReadOnlyList<ChatMessage> History { get; }

    public string SystemInstruction { get; }
}

public sealed record ModelResponse
{
    public ModelResponse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = content;
    }

    public string Content { get; }
}

public interface IModelProvider
{
    string ProviderId { get; }

    string SelectedModelId { get; }

    Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken);

    Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken);
}

public interface IRoutableModelProvider : IModelProvider;

public enum ProviderFailureKind
{
    Unknown,
    Configuration,
    ConsentRequired,
    CredentialMissing,
    Unavailable,
    Authentication,
    RateLimited,
    Timeout,
    InvalidResponse,
}

public sealed class ModelProviderException : Exception
{
    public ModelProviderException(
        ProviderFailureKind failureKind,
        string statusCode,
        Exception? innerException = null)
        : base(GetSafeMessage(failureKind), innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusCode);
        FailureKind = failureKind;
        StatusCode = statusCode;
    }

    public ProviderFailureKind FailureKind { get; }

    public string StatusCode { get; }

    private static string GetSafeMessage(ProviderFailureKind failureKind)
    {
        return failureKind switch
        {
            ProviderFailureKind.Configuration =>
                "The model provider configuration is incomplete.",
            ProviderFailureKind.ConsentRequired =>
                "Cloud data consent is required before contacting this provider.",
            ProviderFailureKind.CredentialMissing =>
                "The model provider credential is unavailable.",
            ProviderFailureKind.Unavailable =>
                "The model provider is unavailable.",
            ProviderFailureKind.Authentication =>
                "The model provider rejected the configured credential.",
            ProviderFailureKind.RateLimited =>
                "The model provider is temporarily rate limited.",
            ProviderFailureKind.Timeout =>
                "The model provider request timed out.",
            ProviderFailureKind.InvalidResponse =>
                "The model provider returned an invalid response.",
            _ => "The model provider request failed.",
        };
    }
}
