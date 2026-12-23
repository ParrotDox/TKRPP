using System.Text.Json;
using TKRPP.AI;

namespace TKRPP.AI.Tests;

public sealed class AiResponseParserTests
{
    private const string ValidDraftJson =
        """{"topic":"Круговорот воды","summary":"Вода меняет состояние.","conspect":"Испарение, конденсация, осадки.","tasks":["Объясните, как образуются облака."],"keywords":["конденсация","осадки"]}""";

    [Fact]
    public void TryParse_ValidResponse_ReturnsDraftWithTrimmedValues()
    {
        var body = Envelope($$"""
            {
              "topic": "  Круговорот воды  ",
              "summary": "Вода меняет состояние.",
              "conspect": "Испарение, конденсация, осадки.",
              "tasks": [" Объясните, как образуются облака. "],
              "keywords": ["конденсация", "осадки"]
            }
            """);

        var parsed = AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft);

        Assert.True(parsed);
        Assert.NotNull(draft);
        Assert.Equal("Круговорот воды", draft.Topic);
        Assert.Equal("Вода меняет состояние.", draft.Summary);
        Assert.Equal("Испарение, конденсация, осадки.", draft.Conspect);
        Assert.Empty(draft.Tasks);
        Assert.Equal(["конденсация", "осадки"], draft.Keywords);
    }

    [Fact]
    public void TryParse_CodeFencedJson_ReturnsDraft()
    {
        var body = Envelope("```json\n" + ValidDraftJson + "\n```");

        var parsed = AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft);

        Assert.True(parsed);
        Assert.Equal("Круговорот воды", draft?.Topic);
    }

    [Fact]
    public void TryParse_EmptyArrays_AreAllowedByContract()
    {
        var content = """{"topic":"Тема","summary":"Итог","conspect":"Конспект","keywords":[]}""";
        var body = Envelope(content);

        var parsed = AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft);

        Assert.True(parsed);
        Assert.Empty(draft!.Tasks);
        Assert.Empty(draft.Keywords);
    }

    [Fact]
    public void TryParse_ConspectWithExercises_DropsExercisesAndKeepsFollowingNotes()
    {
        var body = Envelope("""{"topic":"Тема","summary":"Итог","conspect":"Введение.\n### Задания\n- Решите задачу.\n### Итог\nГлавный вывод.","keywords":[]}""");

        Assert.True(AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft));
        Assert.Equal("Введение.\n### Итог\nГлавный вывод.", draft.Conspect);
        Assert.Empty(draft.Tasks);
    }

    [Theory]
    [InlineData("""[]""")]
    [InlineData("""[{"question":"Что происходит?"}]""")]
    public void TryParse_QuestionAnswerWithoutAnswers_ReturnsFalse(string pairs)
    {
        var body = Envelope($$"""{"topic":"Тема","summary":"Итог","qa":{{pairs}},"keywords":[]}""");

        Assert.False(AiResponseParser.TryParse(body, PreferenceValues.Qa, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("""{"choices":[]}""")]
    [InlineData("""{"choices":[{"message":{"content":""}}]}""")]
    [InlineData("""{"choices":[{"message":{}}]}""")]
    [InlineData("""{"error":"provider error"}""")]
    public void TryParse_InvalidEnvelope_ReturnsFalse(string body)
    {
        var parsed = AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft);

        Assert.False(parsed);
        Assert.Null(draft);
    }

    [Theory]
    [InlineData("""{"summary":"s","conspect":"c","tasks":[],"keywords":[]}""")]
    [InlineData("""{"topic":"t","conspect":"c","tasks":[],"keywords":[]}""")]
    [InlineData("""{"topic":"t","summary":"s","tasks":[],"keywords":[]}""")]
    [InlineData("""{"topic":"t","summary":"s","conspect":"c","tasks":[]}""")]
    [InlineData("""{"topic":"  ","summary":"s","conspect":"c","tasks":[],"keywords":[]}""")]
    [InlineData("""{"topic":"t","summary":null,"conspect":"c","tasks":[],"keywords":[]}""")]
    [InlineData("""{"topic":"t","summary":"s","conspect":"c","tasks":[],"keywords":[" "] }""")]
    [InlineData("""[]""")]
    [InlineData("""{broken""")]
    public void TryParse_InvalidDraftContent_ReturnsFalse(string content)
    {
        var body = Envelope(content);

        var parsed = AiResponseParser.TryParse(body, PreferenceValues.Conspect, out var draft);

        Assert.False(parsed);
        Assert.Null(draft);
    }

    private static string Envelope(string content) =>
        JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new { message = new { content } }
            }
        });
}
