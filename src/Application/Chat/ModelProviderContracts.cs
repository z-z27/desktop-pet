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
        IReadOnlyList<ChatMessage> history)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        ArgumentNullException.ThrowIfNull(history);

        Prompt = prompt;
        History = history.ToArray();
    }

    public string Prompt { get; }

    public IReadOnlyList<ChatMessage> History { get; }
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

    Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken);

    Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken);
}
