using System.Text;
using TKRPP.AI;

namespace TKRPP.Server.Contracts;

/// <summary>
/// Тело запроса POST /api/v1/generate по openapi.yaml.
/// </summary>
public sealed record GenerationRequest
{
    public string? Text { get; init; }

    public PromptSettingsRequest? PromptSettings { get; init; }
}

public sealed record PromptSettingsRequest
{
    public string? DetailLevel { get; init; }

    public string? WritingStyle { get; init; }

    public string? OutputFormat { get; init; }

    public string? UserPrompt { get; init; }
}

/// <summary>
/// Черновик карточки в ответе API.
/// </summary>
public sealed record CardDraftResponse(
    string Topic,
    string Summary,
    string Conspect,
    IReadOnlyList<string> Tasks,
    IReadOnlyList<string> Keywords);

public static class GenerationRequestValidator
{
    public const int MaxTextLength = 200000;
    public const int MaxUserPromptLength = 2000;

    public static bool TryValidate(GenerationRequest? request, out GenerationInput? input)
    {
        input = null;
        if (request?.Text is null)
        {
            return false;
        }

        var text = request.Text.Trim();
        if (text.Length == 0 || CountRunes(text) > MaxTextLength)
        {
            return false;
        }

        var settings = request.PromptSettings;
        var detailLevel = settings?.DetailLevel ?? PreferenceValues.Brief;
        if (!PreferenceValues.IsDetailLevel(detailLevel))
        {
            return false;
        }

        var writingStyle = settings?.WritingStyle ?? PreferenceValues.Formal;
        if (!PreferenceValues.IsWritingStyle(writingStyle))
        {
            return false;
        }

        var outputFormat = settings?.OutputFormat ?? PreferenceValues.Conspect;
        if (!PreferenceValues.IsOutputFormat(outputFormat))
        {
            return false;
        }

        var userPrompt = settings?.UserPrompt ?? string.Empty;
        if (CountRunes(userPrompt) > MaxUserPromptLength)
        {
            return false;
        }

        input = new GenerationInput(
            text,
            new GenerationPreferences
            {
                DetailLevel = detailLevel,
                WritingStyle = writingStyle,
                OutputFormat = outputFormat,
                UserPrompt = userPrompt
            });
        return true;
    }

    private static int CountRunes(string value) => value.EnumerateRunes().Count();
}
