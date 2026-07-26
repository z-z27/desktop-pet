using System.Text.Json;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Chat;

public sealed class MockProvider : IRoutableModelProvider
{
    public const string Id = "mock";
    public const string ModelId = "mock-companion-v1";

    private static readonly TimeSpan NormalDelay =
        TimeSpan.FromMilliseconds(450);
    private static readonly TimeSpan SlowDelay =
        TimeSpan.FromSeconds(5);

    public string ProviderId => Id;

    public string SelectedModelId => ModelId;

    public Task<ProviderHealth> CheckHealthAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            new ProviderHealth(
                isAvailable: true,
                statusCode: "offline_ready"));
    }

    public Task<IReadOnlyList<ModelInfo>> ListModelsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ModelInfo> models =
        [
            new ModelInfo(ModelId, "Offline Mock Companion"),
        ];
        return Task.FromResult(models);
    }

    public async Task<ModelResponse> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var delay = request.Prompt.Contains(
            "取消测试",
            StringComparison.Ordinal)
            ? SlowDelay
            : NormalDelay;
        await Task.Delay(delay, cancellationToken);

        if (request.Prompt.Contains("测试错误", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Synthetic MockProvider failure.");
        }

        if (request.Prompt.Contains("测试非法响应", StringComparison.Ordinal))
        {
            return new ModelResponse(
                "这是 MockProvider 的纯文本降级回复，应用仍然可以安全显示。");
        }

        if (request.Prompt.Contains("测试长回复", StringComparison.Ordinal))
        {
            return CreateProtocolResponse(
                "这是一条专门用于检查气泡布局的较长回复。气泡应当随着换行自动增加高度，完整显示圆角边框，并且始终停留在当前显示器的可用区域内。聊天窗口会保留完整内容，而角色旁边的气泡只展示有长度上限的摘要，避免长文本遮挡桌面。",
                "neutral",
                "talk");
        }

        var (reply, emotion, behavior) = SelectResponse(request.Prompt);
        return CreateProtocolResponse(reply, emotion, behavior);
    }

    private static ModelResponse CreateProtocolResponse(
        string reply,
        string emotion,
        string behavior)
    {
        var content = JsonSerializer.Serialize(
            new
            {
                version = "1.0",
                reply,
                emotion,
                behavior_intent = behavior,
                animation_hint = "talk",
                actions = Array.Empty<object>(),
                memory_candidates = Array.Empty<object>(),
            });
        return new ModelResponse(content);
    }

    private static (string Reply, string Emotion, string Behavior)
        SelectResponse(string prompt)
    {
        if (
            prompt.Contains("难过", StringComparison.Ordinal) ||
            prompt.Contains("伤心", StringComparison.Ordinal) ||
            prompt.Contains("累", StringComparison.Ordinal)
        )
        {
            return (
                "我在这里陪着你。先慢一点也没关系。",
                "concerned",
                "comfort");
        }

        if (
            prompt.Contains("开心", StringComparison.Ordinal) ||
            prompt.Contains("好消息", StringComparison.Ordinal)
        )
        {
            return (
                "太好啦！这件事值得一起庆祝。",
                "happy",
                "celebrate");
        }

        if (
            prompt.Contains("晚安", StringComparison.Ordinal) ||
            prompt.Contains("睡觉", StringComparison.Ordinal)
        )
        {
            return (
                "晚安，休息好了我们再继续聊。",
                "tired",
                "sleep");
        }

        return (
            "收到啦。我现在使用离线 MockProvider，可以继续陪你测试聊天。",
            "neutral",
            "talk");
    }
}
