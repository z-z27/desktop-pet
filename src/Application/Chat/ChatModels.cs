using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;

namespace DesktopPet.Application.Chat;

public enum ChatMessageRole
{
    User,
    Assistant,
}

public sealed record ChatMessage
{
    public ChatMessage(ChatMessageRole role, string content)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        Role = role;
        Content = content;
    }

    public ChatMessageRole Role { get; }

    public string Content { get; }
}

public sealed record PetResponse(
    string ProtocolVersion,
    string Reply,
    Mood Emotion,
    PetBehavior? Behavior);

public sealed record PetResponseParseResult(
    PetResponse Response,
    bool UsedFallback,
    bool ExtractedJson);

public sealed record ChatTurnResult(
    ChatMessage UserMessage,
    ChatMessage AssistantMessage,
    PetResponse Response,
    bool UsedFallback);

public sealed record ChatProviderSnapshot(
    string ProviderId,
    bool IsAvailable,
    string StatusCode,
    string ModelId);

public sealed class ChatInputException(string message)
    : ArgumentException(message);

public sealed class ChatBusyException()
    : InvalidOperationException("A chat generation is already active.");

public sealed class ChatGenerationException(Exception innerException)
    : Exception("The model provider could not generate a safe response.", innerException);
