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
        Assert.Contains("\"qa\"", messages.System);
        Assert.Contains("\"question\"", messages.System);
        Assert.Contains("\"answer\"", messages.System);
        Assert.Contains("qa — непустой массив", messages.System);
        Assert.DoesNotContain("\"tasks\"", messages.System);
        Assert.Contains("охвати каждую основную тему отдельным вопросом", messages.System);
        Assert.Contains("в вопросах и ответах суммарно", messages.System);
        Assert.Contains("2–3 предложения", messages.System);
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
        Assert.Contains("непустая строка JSON", messages.System);
        Assert.Contains("блоки с главными мыслями", messages.System);
        Assert.Contains("Сделай карточку понятной без исходного документа", messages.System);
        Assert.Contains("опусти отсылку и пропусти недостающие детали", messages.System);
        Assert.Contains("Заголовок пиши отдельной строкой", messages.System);
        Assert.Contains("Для короткого источника достаточно одного предложения", messages.System);
        Assert.Contains("\\n\\n", messages.System);
        Assert.Contains("(нет)", messages.User);
        Assert.Contains("Текст лекции", messages.User);
    }

    [Fact]
    public void Build_DetailedConspect_RequestsHeadedBlocksWithSourceDetails()
    {
        var input = new GenerationInput("Текст лекции", new GenerationPreferences
        {
            DetailLevel = PreferenceValues.Detailed,
            OutputFormat = PreferenceValues.Conspect
        });

        var messages = PromptBuilder.Build(input);

        Assert.Contains("отдельный блок для каждой основной темы", messages.System);
        Assert.Contains("условиями или примерами из источника", messages.System);
        Assert.Contains("Заголовок пиши отдельной строкой", messages.System);
    }

    [Theory]
    [InlineData(PreferenceValues.Brief, 100, "до 100")]
    [InlineData(PreferenceValues.Brief, 4000, "от 120 до 240")]
    [InlineData(PreferenceValues.Brief, 18000, "от 540 до 1080")]
    [InlineData(PreferenceValues.Detailed, 18000, "от 1440 до 2700")]
    [InlineData(PreferenceValues.Detailed, 50000, "от 3200 до 5500")]
    public void Build_ContentLengthGuide_DependsOnSourceLengthAndDetailLevel(
        string detailLevel, int sourceLength, string expectedRange)
    {
        var input = new GenerationInput(new string('а', sourceLength), new GenerationPreferences
        {
            DetailLevel = detailLevel
        });

        var messages = PromptBuilder.Build(input);

        Assert.Contains($"{expectedRange} символов в поле conspect", messages.System);
        Assert.Contains("Summary считай отдельно", messages.System);
    }
}
