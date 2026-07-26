using System.Net;
using System.Text.Json;
using DesktopPet.Application.Chat;
using DesktopPet.Infrastructure.Chat;
using DesktopPet.Infrastructure.Configuration;
using Xunit;

namespace DesktopPet.Tests;

public sealed class HttpModelProviderTests
{
    [Fact]
    public async Task OpenAICompatibleProviderListsModelsWithCredential()
    {
        string? observedCredential = null;
        var handler = new DelegateHandler(request =>
        {
            observedCredential =
                request.Headers.Authorization?.Parameter;
            Assert.Equal(
                "https://api.deepseek.com/models",
                request.RequestUri?.AbsoluteUri);
            return JsonResponse(
                """{"data":[{"id":"model-b"},{"id":"model-a"}]}""");
        });
        var provider = CreateOpenAIProvider(
            handler,
            selectedModel: "model-a");

        var models = await provider.ListModelsAsync(
            CancellationToken.None);

        Assert.Equal("<unit-test-secret>", observedCredential);
        Assert.Equal(
            ["model-a", "model-b"],
            models.Select(model => model.Id));
    }

    [Fact]
    public async Task OpenAICompatibleProviderSendsProtocolAndHistory()
    {
        string? requestJson = null;
        var handler = new DelegateHandler(request =>
        {
            requestJson = request.Content!
                .ReadAsStringAsync()
                .GetAwaiter()
                .GetResult();
            return JsonResponse(
                """
                {"choices":[{"message":{"content":"{\"version\":\"1.0\",\"reply\":\"你好\",\"emotion\":\"neutral\",\"behavior_intent\":\"talk\",\"actions\":[],\"memory_candidates\":[]}"}}]}
                """);
        });
        var provider = CreateOpenAIProvider(
            handler,
            selectedModel: "model-a");
        var request = new ModelRequest(
            "现在呢？",
            [
                new ChatMessage(ChatMessageRole.User, "之前"),
                new ChatMessage(ChatMessageRole.Assistant, "在这里"),
            ]);

        var response = await provider.GenerateAsync(
            request,
            CancellationToken.None);

        using var sent = JsonDocument.Parse(requestJson!);
        Assert.Equal(
            "model-a",
            sent.RootElement.GetProperty("model").GetString());
        var messages = sent.RootElement.GetProperty("messages");
        Assert.Equal(4, messages.GetArrayLength());
        Assert.Equal(
            "system",
            messages[0].GetProperty("role").GetString());
        Assert.Contains(
            "\"version\":\"1.0\"",
            messages[0].GetProperty("content").GetString());
        Assert.Equal(
            "现在呢？",
            messages[3].GetProperty("content").GetString());
        Assert.Contains("\"reply\":\"你好\"", response.Content);
    }

    [Fact]
    public async Task OpenAICompatibleProviderMapsAuthenticationWithoutBodyLeak()
    {
        var handler = new DelegateHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(
                    "sensitive upstream diagnostic"),
            });
        var provider = CreateOpenAIProvider(
            handler,
            selectedModel: "model-a");

        var exception = await Assert.ThrowsAsync<ModelProviderException>(
            () => provider.GenerateAsync(
                new ModelRequest("你好", []),
                CancellationToken.None));

        Assert.Equal(
            ProviderFailureKind.Authentication,
            exception.FailureKind);
        Assert.Equal("authentication_failed", exception.StatusCode);
        Assert.DoesNotContain(
            "sensitive",
            exception.ToString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OllamaProviderListsModelsAndGeneratesJson()
    {
        var requestCount = 0;
        string? generationJson = null;
        var handler = new DelegateHandler(request =>
        {
            requestCount++;
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal(
                    "http://127.0.0.1:11434/api/tags",
                    request.RequestUri?.AbsoluteUri);
                return JsonResponse(
                    """
                    {"models":[{"name":"qwen2.5-coder:7b"},{"name":"qwen3.5:9b"}]}
                    """);
            }

            generationJson = request.Content!
                .ReadAsStringAsync()
                .GetAwaiter()
                .GetResult();
            Assert.Equal(
                "http://127.0.0.1:11434/api/chat",
                request.RequestUri?.AbsoluteUri);
            return JsonResponse(
                """
                {"message":{"role":"assistant","content":"{\"version\":\"1.0\",\"reply\":\"本地回复\",\"emotion\":\"happy\",\"behavior_intent\":\"talk\",\"actions\":[],\"memory_candidates\":[]}"}}
                """);
        });
        var defaults = ProviderSettings.CreateDefault();
        var settings = defaults with
        {
            ActiveProviderId = ProviderIds.Ollama,
            Ollama = defaults.Ollama with
            {
                ModelId = "qwen3.5:9b",
            },
        };
        var service = new ProviderSettingsService(
            new InMemoryProviderSettingsStore(settings));
        using var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        var provider = new OllamaProvider(client, service);

        var models = await provider.ListModelsAsync(
            CancellationToken.None);
        var response = await provider.GenerateAsync(
            new ModelRequest("你好", []),
            CancellationToken.None);

        Assert.Equal(
            ["qwen3.5:9b", "qwen2.5-coder:7b"],
            models.Select(model => model.Id));
        using var sent = JsonDocument.Parse(generationJson!);
        Assert.Equal(
            "json",
            sent.RootElement.GetProperty("format").GetString());
        Assert.False(sent.RootElement.GetProperty("stream").GetBoolean());
        Assert.False(sent.RootElement.GetProperty("think").GetBoolean());
        Assert.Contains("本地回复", response.Content);
        Assert.Equal(2, requestCount);
    }

    private static OpenAICompatibleProvider CreateOpenAIProvider(
        HttpMessageHandler handler,
        string selectedModel)
    {
        var defaults = ProviderSettings.CreateDefault();
        var settings = defaults with
        {
            ActiveProviderId = ProviderIds.OpenAICompatible,
            CloudDataConsent = true,
            OpenAICompatible = defaults.OpenAICompatible with
            {
                ModelId = selectedModel,
            },
        };
        var service = new ProviderSettingsService(
            new InMemoryProviderSettingsStore(settings));
        var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        return new OpenAICompatibleProvider(
            client,
            service,
            new FakeCredentialStore());
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                json,
                System.Text.Encoding.UTF8,
                "application/json"),
        };
    }

    private sealed class DelegateHandler(
        Func<HttpRequestMessage, HttpResponseMessage> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(handler(request));
        }
    }

    private sealed class FakeCredentialStore : IProviderCredentialStore
    {
        public bool Contains(string credentialReference)
        {
            return true;
        }

        public string? Read(string credentialReference)
        {
            return "<unit-test-secret>";
        }

        public void Write(string credentialReference, string secret)
        {
            throw new NotSupportedException();
        }

        public bool Delete(string credentialReference)
        {
            throw new NotSupportedException();
        }
    }
}
