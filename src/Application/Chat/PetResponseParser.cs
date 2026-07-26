using System.Text;
using System.Text.Json;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;

namespace DesktopPet.Application.Chat;

public sealed class PetResponseParser
{
    public const int MaximumRawResponseLength = 16_384;
    public const int MaximumReplyLength = 2_000;

    private const string ProtocolVersion = "1.0";
    private const string EmptyReplyFallback = "我暂时没有想好怎么回答。";

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 16,
    };

    public PetResponseParseResult Parse(string? rawResponse)
    {
        var normalized = NormalizeBounded(
            rawResponse,
            MaximumRawResponseLength);
        if (TryParseObject(normalized, out var root))
        {
            return ParseObject(root, extractedJson: false);
        }

        if (
            TryExtractFirstObject(normalized, out var objectText) &&
            TryParseObject(objectText, out root)
        )
        {
            return ParseObject(root, extractedJson: true);
        }

        var reply = NormalizeBounded(normalized, MaximumReplyLength);
        if (string.IsNullOrWhiteSpace(reply))
        {
            reply = EmptyReplyFallback;
        }

        return new PetResponseParseResult(
            new PetResponse(
                ProtocolVersion,
                reply,
                Mood.Neutral,
                PetBehavior.Talk),
            UsedFallback: true,
            ExtractedJson: false);
    }

    private static PetResponseParseResult ParseObject(
        JsonElement root,
        bool extractedJson)
    {
        var usedFallback = false;

        var reply = ReadString(root, "reply");
        if (string.IsNullOrWhiteSpace(reply))
        {
            reply = EmptyReplyFallback;
            usedFallback = true;
        }
        else
        {
            var boundedReply = NormalizeBounded(reply, MaximumReplyLength);
            usedFallback |= !string.Equals(
                boundedReply,
                reply.Trim(),
                StringComparison.Ordinal);
            reply = boundedReply;
        }

        var version = ReadString(root, "version");
        if (!string.Equals(version, ProtocolVersion, StringComparison.Ordinal))
        {
            usedFallback = true;
        }

        var emotion = ParseEmotion(ReadString(root, "emotion"), out var emotionValid);
        usedFallback |= !emotionValid;

        var behavior = ParseBehavior(
            ReadString(root, "behavior_intent"),
            out var behaviorValid);
        usedFallback |= !behaviorValid;

        return new PetResponseParseResult(
            new PetResponse(
                ProtocolVersion,
                reply,
                emotion,
                behavior),
            usedFallback,
            extractedJson);
    }

    private static Mood ParseEmotion(string? value, out bool valid)
    {
        valid = true;
        return value?.Trim().ToLowerInvariant() switch
        {
            "neutral" => Mood.Neutral,
            "happy" => Mood.Happy,
            "sad" => Mood.Sad,
            "curious" => Mood.Curious,
            "tired" => Mood.Tired,
            "concerned" => Mood.Concerned,
            _ => Invalid(Mood.Neutral, out valid),
        };
    }

    private static PetBehavior? ParseBehavior(string? value, out bool valid)
    {
        valid = true;
        return value?.Trim().ToLowerInvariant() switch
        {
            "idle" => PetBehavior.Idle,
            "talk" => PetBehavior.Talk,
            "celebrate" => PetBehavior.Celebrate,
            "comfort" => PetBehavior.Comfort,
            "encourage" => PetBehavior.Happy,
            "sleep" => PetBehavior.Sleep,
            "wake_up" => PetBehavior.WakeUp,
            "none" => null,
            _ => Invalid<PetBehavior?>(PetBehavior.Talk, out valid),
        };
    }

    private static T Invalid<T>(T fallback, out bool valid)
    {
        valid = false;
        return fallback;
    }

    private static string? ReadString(JsonElement root, string propertyName)
    {
        return
            root.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;
    }

    private static bool TryParseObject(
        string text,
        out JsonElement root)
    {
        root = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text, JsonOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            root = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryExtractFirstObject(
        string text,
        out string objectText)
    {
        objectText = string.Empty;

        for (var start = 0; start < text.Length; start++)
        {
            if (text[start] != '{')
            {
                continue;
            }

            var depth = 0;
            var inString = false;
            var escaped = false;
            for (var index = start; index < text.Length; index++)
            {
                var current = text[index];
                if (inString)
                {
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (current == '\\')
                    {
                        escaped = true;
                    }
                    else if (current == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (current == '"')
                {
                    inString = true;
                }
                else if (current == '{')
                {
                    depth++;
                }
                else if (current == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        objectText = text[start..(index + 1)];
                        if (TryParseObject(objectText, out _))
                        {
                            return true;
                        }

                        break;
                    }
                }
            }
        }

        objectText = string.Empty;
        return false;
    }

    private static string NormalizeBounded(
        string? value,
        int maximumLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(value.Length, maximumLength));
        foreach (var character in value)
        {
            if (
                char.IsControl(character) &&
                character is not '\r' and not '\n' and not '\t'
            )
            {
                continue;
            }

            if (builder.Length >= maximumLength)
            {
                break;
            }

            builder.Append(character);
        }

        return builder.ToString().Trim();
    }
}
