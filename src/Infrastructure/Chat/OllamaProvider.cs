using System.Text.Json;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Chat;

public sealed class OllamaProvider : IRoutableModelProvider
{
    public const string Id = ProviderIds.Ollama;

    private readonly HttpClient _httpClient;
    private readonly ProviderSettingsService _settingsService;

    public OllamaProvider(
        HttpClient httpClient,
        ProviderSettingsService settingsService)
    {
        _httpClient = httpClient
            ?? throw new ArgumentNullException(nameof(httpClient));
        _settingsService = settingsService
            ?? throw new ArgumentNullException(nameof(settingsService));
    }

    public string ProviderId => Id;

    public string SelectedModelId =>
        string.IsNullOrWhiteSpace(_settingsService.Current.Ollama.ModelId)
            ? "none"
            : _settingsService.Current.Ollama.ModelId;

    public async Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            _ = await ListModelsAsync(cancellationToken);
            return new ProviderHealth(true, "ready");
        }
        catch (ModelProviderException exception)
        {
            return new ProviderHealth(false, exception.StatusCode);
        }
    }

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken)
    {
        var settings = _settingsService.Current.Ollama;
        var baseUri = ProviderSettingsValidator.ParseValidatedBaseUri(
            settings,
            ProviderId);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            ProviderHttpSupport.CreateEndpoint(baseUri, "api/tags"));
        request.Headers.UserAgent.ParseAdd("DesktopPet/0.5");

        using var response = await ProviderHttpSupport.SendAsync(
            _httpClient,
            request,
            cancellationToken);
        ProviderHttpSupport.EnsureSuccess(response);
        var responseText =
            await ProviderHttpSupport.ReadBoundedTextAsync(
                response,
                cancellationToken);

        try
        {
            using var document = JsonDocument.Parse(responseText);
            if (
                !document.RootElement.TryGetProperty(
                    "models",
                    out var models) ||
                models.ValueKind != JsonValueKind.Array
            )
            {
                throw InvalidResponse();
            }

            return models
                .EnumerateArray()
                .Select(ReadModel)
                .Where(model => model is not null)
                .Cast<ModelInfo>()
                .DistinctBy(model => model.Id, StringComparer.Ordinal)
                .OrderByDescending(
                    model => string.Equals(
                        model.Id,
                        settings.ModelId,
                        StringComparison.Ordinal))
                .ThenBy(model => model.Id, StringComparer.Ordinal)
                .ToArray();
        }
        catch (JsonException exception)
        {
            throw InvalidResponse(exception);
        }
    }

    public async Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = _settingsService.Current.Ollama;
        if (string.IsNullOrWhiteSpace(settings.ModelId))
        {
            throw new ModelProviderException(
                ProviderFailureKind.Configuration,
                "model_not_selected");
        }

        var payload = JsonSerializer.Serialize(
            new
            {
                model = settings.ModelId,
                messages = BuildMessages(request),
                stream = false,
                think = false,
                format = "json",
                options = new
                {
                    temperature = 0.4,
                    num_predict = 768,
                },
            });
        var baseUri = ProviderSettingsValidator.ParseValidatedBaseUri(
            settings,
            ProviderId);
        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            ProviderHttpSupport.CreateEndpoint(baseUri, "api/chat"))
        {
            Content = ProviderHttpSupport.CreateJsonContent(payload),
        };
        httpRequest.Headers.UserAgent.ParseAdd("DesktopPet/0.5");

        using var response = await ProviderHttpSupport.SendAsync(
            _httpClient,
            httpRequest,
            cancellationToken);
        ProviderHttpSupport.EnsureSuccess(response);
        var responseText =
            await ProviderHttpSupport.ReadBoundedTextAsync(
                response,
                cancellationToken);

        try
        {
            using var document = JsonDocument.Parse(responseText);
            var root = document.RootElement;
            if (
                !root.TryGetProperty("message", out var message) ||
                !message.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(content.GetString())
            )
            {
                throw InvalidResponse();
            }

            return new ModelResponse(content.GetString()!);
        }
        catch (JsonException exception)
        {
            throw InvalidResponse(exception);
        }
    }

    private static object[] BuildMessages(ModelRequest request)
    {
        return
        [
            new
            {
                role = "system",
                content = request.SystemInstruction,
            },
            .. request.History.Select(message => new
            {
                role = message.Role == ChatMessageRole.User
                    ? "user"
                    : "assistant",
                content = message.Content,
            }),
            new
            {
                role = "user",
                content = request.Prompt,
            },
        ];
    }

    private static ModelInfo? ReadModel(JsonElement element)
    {
        if (
            element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(nameElement.GetString())
        )
        {
            return null;
        }

        var id = nameElement.GetString()!.Trim();
        return new ModelInfo(id, id);
    }

    private static ModelProviderException InvalidResponse(
        Exception? innerException = null)
    {
        return new ModelProviderException(
            ProviderFailureKind.InvalidResponse,
            "invalid_provider_response",
            innerException);
    }
}
