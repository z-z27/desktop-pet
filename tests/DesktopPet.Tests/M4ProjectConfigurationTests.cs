using System.Text;
using System.Text.Json;
using DesktopPet.Application.Chat;
using DesktopPet.Infrastructure.Chat;
using DesktopPet.Infrastructure.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DesktopPet.Tests;

public sealed class M4ProjectConfigurationTests
{
    [Fact]
    public void ResponseSchemaAndM4DecisionDocumentsExist()
    {
        var schemaPath = Path.Combine(
            RepositoryRoot,
            "schemas",
            "pet-response.schema.json");
        using var schema = JsonDocument.Parse(File.ReadAllText(schemaPath));

        Assert.Equal(
            "1.0",
            schema.RootElement
                .GetProperty("properties")
                .GetProperty("version")
                .GetProperty("const")
                .GetString());
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "m4-implementation-plan.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "decisions",
                    "ADR-008-m4-chat-and-mock-provider.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "windows-11-m4-chat-acceptance.md")));
    }

    [Fact]
    public void ApplicationChatBoundaryHasNoForbiddenFrameworkDependency()
    {
        var sources = ReadDirectorySources(
            "src",
            "Application",
            "Chat");

        Assert.DoesNotContain("Godot", sources);
        Assert.DoesNotContain("Live2D", sources);
        Assert.DoesNotContain("HttpClient", sources);
        Assert.DoesNotContain("Serilog", sources);
        Assert.DoesNotContain("Sqlite", sources);
    }

    [Fact]
    public void M4OfflineMockProviderRemainsDeterministic()
    {
        var source = ReadRepositoryFile(
            "src",
            "Infrastructure",
            "Chat",
            "MockProvider.cs");

        Assert.Contains("class MockProvider", source);
        Assert.DoesNotContain("HttpClient", source);
        Assert.DoesNotContain("Authorization", source);
        Assert.DoesNotContain("ApiKey", source);
        Assert.DoesNotContain("ILogger", source);
    }

    [Fact]
    public void RuntimeDefaultsTheChatServiceToMockThroughTheM5Router()
    {
        var repositoryRoot = RepositoryRoot;
        using var host = RuntimeBootstrap.Create(
            repositoryRoot,
            ProviderSettings.CreateDefault());

        var provider = host.Services.GetRequiredService<IModelProvider>();
        var service = host.Services.GetRequiredService<ChatService>();

        Assert.IsType<ModelRouter>(provider);
        Assert.Equal(MockProvider.Id, service.ProviderId);
    }

    [Fact]
    public void GodotSceneAndWindowsShellExposeBoundedChatUiEntryPoints()
    {
        var scene = ReadRepositoryFile(
            "scenes",
            "bootstrap",
            "Main.tscn");
        var shell = ReadRepositoryFile(
            "src",
            "Presentation",
            "Windowing",
            "DesktopWindowShell.cs");
        var controller = ReadRepositoryFile(
            "src",
            "Presentation",
            "Chat",
            "ChatInterfaceController.cs");

        Assert.Contains("ChatInterfaceController.cs", scene);
        Assert.Contains("[node name=\"ChatInterface\"", scene);
        Assert.Contains("Open Chat", shell);
        Assert.Contains("MouseButton.Right", shell);
        Assert.Contains("_isInteractivePoint(mouseButton.Position)", shell);
        Assert.Contains("ForceNative = true", controller);
        Assert.DoesNotContain("Transient = true", controller);
        Assert.Contains("new ScrollContainer", controller);
        Assert.Contains("CreateMessageBubble", controller);
        Assert.DoesNotContain("BbcodeEnabled = true", controller);
        Assert.Contains("Title = \"DesktopPet\"", controller);
        Assert.DoesNotContain(
            "ShowBubble(\"思考中",
            controller);
        Assert.DoesNotContain(
            "Text = fromUser ? \"你\" : \"桌宠\"",
            controller);
        Assert.Contains("MaxLength = ChatService.MaximumInputLength", controller);
        Assert.Contains("CalculateBubbleHeight", controller);
        Assert.Contains("BubbleMaximumHeight", controller);
    }

    [Fact]
    public void M4VerificationScriptsCheckOfflinePathsAndChatPrivacy()
    {
        var smoke = ReadRepositoryFile(
            "scripts",
            "m4-chat-smoke.ps1");

        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "scripts",
                    "run-m4-local.ps1")));
        Assert.Contains("--m4-chat-smoke", smoke);
        Assert.Contains("normal response passed", smoke);
        Assert.Contains("fallback response passed", smoke);
        Assert.Contains("dynamic bubble passed", smoke);
        Assert.Contains("cancellation passed", smoke);
        Assert.Contains("safe failure passed", smoke);
        Assert.Contains("exposed complete chat content", smoke);
    }

    private static string ReadDirectorySources(params string[] pathParts)
    {
        var directory = Path.Combine([RepositoryRoot, .. pathParts]);
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Select(File.ReadAllText));
    }

    private static string ReadRepositoryFile(params string[] pathParts)
    {
        return File.ReadAllText(
            Path.Combine([RepositoryRoot, .. pathParts]),
            Encoding.UTF8);
    }

    private static string RepositoryRoot => FindRepositoryRoot();

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the DesktopPet repository root.");
    }
}
