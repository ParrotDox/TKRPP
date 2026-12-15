using TKRPP.AI;

namespace TKRPP.AI.Tests;

public sealed class PromptBuilderTests
{
    [Fact]
    public void Build_IncludesTextPreferencesAndUserPrompt()
    {
        var input = new GenerationInput(
            "Вода испаряется под действием тепла.",
            new GenerationPreferences
            {
                DetailLevel = PreferenceValues.Detailed,
                WritingStyle = PreferenceValues.Conversational,
                OutputFormat = PreferenceValues.Qa,
                UserPrompt = "Объясни термин «конденсация»."
            });

        var messages = PromptBuilder.Build(input);

        Assert.Contains("подробно", messages.System);
        Assert.Contains("разговорный", messages.System);
        Assert.Contains("вопрос-ответ", messages.System);
        Assert.Contains("\"topic\"", messages.System);
        Assert.Contains("\"summary\"", messages.System);
        Assert.Contains("\"conspect\"", messages.System);
        Assert.Contains("\"tasks\"", messages.System);
        Assert.Contains("\"keywords\"", messages.System);
        Assert.Contains("Объясни термин «конденсация».", messages.User);
        Assert.Contains("Вода испаряется под действием тепла.", messages.User);
    }

    [Fact]
    public void Build_WithoutUserPrompt_UsesDefaultMarker()
    {
        var input = new GenerationInput(
            "Текст лекции",
            new GenerationPreferences());

        var messages = PromptBuilder.Build(input);

        Assert.Contains("кратко", messages.System);
        Assert.Contains("официальный", messages.System);
        Assert.Contains("связный конспект", messages.System);
        Assert.Contains("(нет)", messages.User);
        Assert.Contains("Текст лекции", messages.User);
    }
}
