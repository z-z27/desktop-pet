using System.Net.Http.Headers;
using System.Text.Json;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Chat;

public sealed class OpenAICompatibleProvider : IRoutableModelProvider
{
    public const string Id = ProviderIds.OpenAICompatible;

    private readonly HttpClient _httpClient;
    private readonly ProviderSettingsService _settingsService;
    private readonly IProviderCredentialStore _credentialStore;

    public OpenAICompatibleProvider(
        HttpClient httpClient,
        ProviderSettingsService settingsService,
        IProviderCredentialStore credentialStore)
    {
        _httpClient = httpClient
            ?? throw new ArgumentNullException(nameof(httpClient));
        _settingsService = settingsService
            ?? throw new ArgumentNullException(nameof(settingsService));
        _credentialStore = credentialStore
            ?? throw new ArgumentNullException(nameof(credentialStore));
    }

    public string ProviderId => Id;

    public string SelectedModelId =>
        string.IsNullOrWhiteSpace(
            _settingsService.Current.OpenAICompatible.ModelId)
            ? "none"
            : _settingsService.Current.OpenAICompatible.ModelId;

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
        var settings = _settingsService.Current.OpenAICompatible;
        var baseUri = ProviderSettingsValidator.ParseValidatedBaseUri(
            settings,
            ProviderId);
        using var request = CreateRequest(
            HttpMethod.Get,
            ProviderHttpSupport.CreateEndpoint(baseUri, "models"),
            settings.CredentialReference);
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
                    "data",
                    out var data) ||
                data.ValueKind != JsonValueKind.Array
            )
            {
                throw InvalidResponse();
            }

            return data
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
        var settings = _settingsService.Current.OpenAICompatible;
        if (string.IsNullOrWhiteSpace(settings.ModelId))
        {
            throw new ModelProviderException(
                ProviderFailureKind.Configuration,
                "model_not_selected");
        }

        var messages = BuildMessages(request);
        var payload = JsonSerializer.Serialize(
            new
            {
                model = settings.ModelId,
                messages,
                stream = false,
                temperature = 0.4,
            });
        var baseUri = ProviderSettingsValidator.ParseValidatedBaseUri(
            settings,
            ProviderId);
        using var httpRequest = CreateRequest(
            HttpMethod.Post,
            ProviderHttpSupport.CreateEndpoint(
                baseUri,
                "chat/completions"),
            settings.CredentialReference);
        httpRequest.Content = ProviderHttpSupport.CreateJsonContent(payload);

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
                !root.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0 ||
                !choices[0].TryGetProperty("message", out var message) ||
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

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        Uri endpoint,
        string credentialReference)
    {
        var credential = _credentialStore.Read(credentialReference);
        if (string.IsNullOrWhiteSpace(credential))
        {
            throw new ModelProviderException(
                ProviderFailureKind.CredentialMissing,
                "credential_missing");
        }

        var request = new HttpRequestMessage(method, endpoint);
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", credential.Trim());
        request.Headers.UserAgent.ParseAdd("DesktopPet/0.5");
        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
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
            !element.TryGetProperty("id", out var idElement) ||
            idElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(idElement.GetString())
        )
        {
            return null;
        }

        var id = idElement.GetString()!.Trim();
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
