using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace TKRPP.AI;

/// <summary>
/// Разбор ответа OpenAI-совместимого провайдера и строгая проверка черновика карточки.
/// </summary>
public static class AiResponseParser
{
    public static bool TryParse(
        string responseBody, string outputFormat, [NotNullWhen(true)] out CardDraft? draft)
    {
        draft = null;
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return false;
        }

        try
        {
            using var envelope = JsonDocument.Parse(responseBody);
            var root = envelope.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0)
            {
                return false;
            }

            var firstChoice = choices[0];
            if (firstChoice.ValueKind != JsonValueKind.Object ||
                !firstChoice.TryGetProperty("message", out var message) ||
                message.ValueKind != JsonValueKind.Object ||
                !message.TryGetProperty("content", out var contentElement) ||
                contentElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var content = contentElement.GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                return false;
            }

            using var document = JsonDocument.Parse(StripCodeFence(content));
            return TryReadDraft(document.RootElement, outputFormat, out draft);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadDraft(
        JsonElement root, string outputFormat, [NotNullWhen(true)] out CardDraft? draft)
    {
        draft = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadRequiredString(root, "topic", out var topic) ||
            !TryReadRequiredString(root, "summary", out var summary) ||
            !TryReadConspect(root, outputFormat, out var conspect) ||
            !TryReadStringArray(root, "keywords", out var keywords))
        {
            return false;
        }

        draft = new CardDraft
        {
            Topic = topic,
            Summary = summary,
            Conspect = conspect,
            Tasks = [],
            Keywords = keywords
        };
        return true;
    }

    private static bool TryReadConspect(
        JsonElement root, string outputFormat, [NotNullWhen(true)] out string? conspect)
    {
        if (outputFormat == PreferenceValues.Qa)
        {
            return TryReadQuestionAnswer(root, out conspect);
        }

        if (!TryReadRequiredString(root, "conspect", out conspect))
        {
            return false;
        }

        var lines = new List<string>();
        var inAssignments = false;
        foreach (var line in conspect.ReplaceLineEndings("\n").Split('\n'))
        {
            var heading = line.Trim().Trim('#', '*', '_', ':', ' ').ToLowerInvariant();
            if (heading is "задания" or "задание" or "упражнения" or "практические задания" or "домашнее задание")
            {
                inAssignments = true;
                continue;
            }

            if (line.TrimStart().StartsWith('#'))
            {
                inAssignments = false;
            }

            if (!inAssignments)
            {
                lines.Add(line);
            }
        }

        conspect = string.Join('\n', lines).Trim();
        return conspect.Length > 0;
    }

    private static bool TryReadQuestionAnswer(JsonElement root, [NotNullWhen(true)] out string? conspect)
    {
        conspect = null;
        if (!root.TryGetProperty("qa", out var pairs) ||
            pairs.ValueKind != JsonValueKind.Array || pairs.GetArrayLength() == 0)
        {
            return false;
        }

        var sections = new List<string>();
        foreach (var pair in pairs.EnumerateArray())
        {
            if (pair.ValueKind != JsonValueKind.Object ||
                !TryReadRequiredString(pair, "question", out var question) ||
                !TryReadRequiredString(pair, "answer", out var answer))
            {
                return false;
            }

            sections.Add($"Вопрос: {question}\nОтвет: {answer}");
        }

        conspect = string.Join("\n\n", sections);
        return true;
    }

    private static bool TryReadRequiredString(
        JsonElement root,
        string propertyName,
        [NotNullWhen(true)] out string? value)
    {
        value = null;
        if (!root.TryGetProperty(propertyName, out var element) ||
            element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var text = element.GetString()?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        value = text;
        return true;
    }

    private static bool TryReadStringArray(
        JsonElement root,
        string propertyName,
        out IReadOnlyList<string> values)
    {
        values = [];
        if (!root.TryGetProperty(propertyName, out var element) ||
            element.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var list = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var text = item.GetString()?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            list.Add(text);
        }

        values = list;
        return true;
    }

    private static string StripCodeFence(string content)
    {
        var text = content.Trim();
        if (!text.StartsWith("```", StringComparison.Ordinal))
        {
            return text;
        }

        var firstNewline = text.IndexOf('\n');
        if (firstNewline < 0)
        {
            return text;
        }

        var body = text[(firstNewline + 1)..];
        var closingFence = body.LastIndexOf("```", StringComparison.Ordinal);
        if (closingFence >= 0)
        {
            body = body[..closingFence];
        }

        return body.Trim();
    }
}
