using DesktopPet.Application.Chat;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class PetResponseParserTests
{
    private readonly PetResponseParser _parser = new();

    [Fact]
    public void ValidProtocolResponseMapsOnlySafeHighLevelFields()
    {
        const string response = """
            {
              "version": "1.0",
              "reply": "太好啦！",
              "emotion": "happy",
              "behavior_intent": "celebrate",
              "animation_hint": "arbitrary_model_motion",
              "actions": [{ "type": "execute_command" }],
              "memory_candidates": [{ "content": "secret" }]
            }
            """;

        var result = _parser.Parse(response);

        Assert.False(result.UsedFallback);
        Assert.False(result.ExtractedJson);
        Assert.Equal("太好啦！", result.Response.Reply);
        Assert.Equal(Mood.Happy, result.Response.Emotion);
        Assert.Equal(PetBehavior.Celebrate, result.Response.Behavior);
        Assert.DoesNotContain(
            result.Response.GetType().GetProperties(),
            property => property.Name is "Actions" or "AnimationHint");
    }

    [Fact]
    public void ParserExtractsTheFirstValidJsonObjectFromWrapperText()
    {
        const string response = """
            模型前缀
            {"version":"1.0","reply":"找到 JSON 了","emotion":"curious","behavior_intent":"talk","actions":[],"memory_candidates":[]}
            模型后缀
            """;

        var result = _parser.Parse(response);

        Assert.True(result.ExtractedJson);
        Assert.False(result.UsedFallback);
        Assert.Equal("找到 JSON 了", result.Response.Reply);
        Assert.Equal(Mood.Curious, result.Response.Emotion);
    }

    [Fact]
    public void InvalidFieldsUseSafeDefaultsWithoutThrowing()
    {
        const string response = """
            {
              "version": "99",
              "reply": "",
              "emotion": "angry",
              "behavior_intent": "run_command"
            }
            """;

        var result = _parser.Parse(response);

        Assert.True(result.UsedFallback);
        Assert.Equal("1.0", result.Response.ProtocolVersion);
        Assert.Equal("我暂时没有想好怎么回答。", result.Response.Reply);
        Assert.Equal(Mood.Neutral, result.Response.Emotion);
        Assert.Equal(PetBehavior.Talk, result.Response.Behavior);
    }

    [Fact]
    public void PlainTextFallsBackToTalk()
    {
        var result = _parser.Parse("这是一条普通文本回复。");

        Assert.True(result.UsedFallback);
        Assert.Equal("这是一条普通文本回复。", result.Response.Reply);
        Assert.Equal(Mood.Neutral, result.Response.Emotion);
        Assert.Equal(PetBehavior.Talk, result.Response.Behavior);
    }

    [Fact]
    public void EmptyOrMalformedResponseNeverThrows()
    {
        var empty = _parser.Parse(null);
        var malformed = _parser.Parse("""{"reply":"未闭合""");

        Assert.Equal("我暂时没有想好怎么回答。", empty.Response.Reply);
        Assert.True(empty.UsedFallback);
        Assert.True(malformed.UsedFallback);
        Assert.Equal(PetBehavior.Talk, malformed.Response.Behavior);
    }

    [Fact]
    public void ReplyAndRawInputAreBounded()
    {
        var oversizedReply = new string('a', PetResponseParser.MaximumReplyLength + 50);
        var result = _parser.Parse(
            $$"""
              {
                "version":"1.0",
                "reply":"{{oversizedReply}}",
                "emotion":"neutral",
                "behavior_intent":"talk"
              }
              """);

        Assert.Equal(
            PetResponseParser.MaximumReplyLength,
            result.Response.Reply.Length);
        Assert.True(result.UsedFallback);
    }
}
