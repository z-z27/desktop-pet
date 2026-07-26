using DesktopPet.Application.Chat;
using DesktopPet.Infrastructure.Configuration;
using Xunit;

namespace DesktopPet.Tests;

public sealed class ProviderSettingsTests
{
    [Fact]
    public void DefaultsAreOfflineAndContainNoModelOrSecret()
    {
        var settings = ProviderSettingsValidator.NormalizeAndValidate(
            ProviderSettings.CreateDefault());

        Assert.Equal(ProviderIds.Mock, settings.ActiveProviderId);
        Assert.False(settings.CloudDataConsent);
        Assert.Equal(
            "http://127.0.0.1:11434",
            settings.Ollama.BaseUrl);
        Assert.Empty(settings.Ollama.ModelId);
        Assert.Empty(settings.OpenAICompatible.ModelId);
        Assert.Equal(
            ProviderSettings.OpenAICredentialReference,
            settings.OpenAICompatible.CredentialReference);
    }

    [Theory]
    [InlineData("http://example.com", ProviderIds.OpenAICompatible)]
    [InlineData("http://192.168.1.10:11434", ProviderIds.Ollama)]
    [InlineData("https://example.com?key=value", ProviderIds.OpenAICompatible)]
    [InlineData("https://user@example.com", ProviderIds.OpenAICompatible)]
    public void UnsafeProviderEndpointsAreRejected(
        string baseUrl,
        string providerId)
    {
        var defaults = ProviderSettings.CreateDefault();
        var settings = providerId switch
        {
            ProviderIds.OpenAICompatible => defaults with
            {
                OpenAICompatible = defaults.OpenAICompatible with
                {
                    BaseUrl = baseUrl,
                },
            },
            ProviderIds.Ollama => defaults with
            {
                Ollama = defaults.Ollama with
                {
                    BaseUrl = baseUrl,
                },
            },
            _ => throw new ArgumentOutOfRangeException(nameof(providerId)),
        };

        Assert.Throws<ProviderSettingsValidationException>(
            () => ProviderSettingsValidator.NormalizeAndValidate(settings));
    }

    [Fact]
    public void LoopbackOpenAICompatibleHttpEndpointIsAllowed()
    {
        var defaults = ProviderSettings.CreateDefault();
        var normalized = ProviderSettingsValidator.NormalizeAndValidate(
            defaults with
            {
                OpenAICompatible = defaults.OpenAICompatible with
                {
                    BaseUrl = "http://localhost:1234/v1/",
                    ModelId = " local-model ",
                },
            });

        Assert.Equal(
            "http://localhost:1234/v1",
            normalized.OpenAICompatible.BaseUrl);
        Assert.Equal(
            "local-model",
            normalized.OpenAICompatible.ModelId);
    }

    [Fact]
    public void JsonStoreRoundTripsOnlyNonSensitiveSettingsAtomically()
    {
        using var temporaryDirectory = new TemporaryDirectory();
        var path = Path.Combine(
            temporaryDirectory.Path,
            "provider-settings.json");
        var store = new JsonProviderSettingsStore(path);
        var defaults = ProviderSettings.CreateDefault();
        var expected = defaults with
        {
            ActiveProviderId = ProviderIds.Ollama,
            RequestTimeoutSeconds = 90,
            Ollama = defaults.Ollama with
            {
                ModelId = "qwen3.5:9b",
            },
        };

        store.Save(expected);
        var actual = store.Load();
        var json = File.ReadAllText(path);

        Assert.Equal(expected, actual);
        Assert.DoesNotContain("apiKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("bearer ", json, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void InvalidJsonFallsBackToOfflineDefaults()
    {
        using var temporaryDirectory = new TemporaryDirectory();
        var path = Path.Combine(
            temporaryDirectory.Path,
            "provider-settings.json");
        File.WriteAllText(path, "{ invalid");
        var store = new JsonProviderSettingsStore(path);

        var settings = store.Load();

        Assert.Equal(ProviderIds.Mock, settings.ActiveProviderId);
        Assert.False(settings.CloudDataConsent);
    }

    [Fact]
    public void SettingsServicePublishesOnlyAfterSuccessfulSave()
    {
        var store = new InMemoryProviderSettingsStore(
            ProviderSettings.CreateDefault());
        var service = new ProviderSettingsService(store);
        ProviderSettings? published = null;
        service.SettingsChanged += settings => published = settings;
        var updated = service.Current with
        {
            ActiveProviderId = ProviderIds.Ollama,
            Ollama = service.Current.Ollama with
            {
                ModelId = "qwen3.5:9b",
            },
        };

        var saved = service.Save(updated);

        Assert.Equal(saved, service.Current);
        Assert.Equal(saved, published);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "DesktopPet.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
