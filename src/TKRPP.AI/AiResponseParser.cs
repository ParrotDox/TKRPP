using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace TKRPP.AI;

/// <summary>
/// Разбор ответа OpenAI-совместимого провайдера и строгая проверка черновика карточки.
/// </summary>
public static class AiResponseParser
{
    public static bool TryParse(string responseBody, [NotNullWhen(true)] out CardDraft? draft)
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
            return TryReadDraft(document.RootElement, out draft);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadDraft(JsonElement root, [NotNullWhen(true)] out CardDraft? draft)
    {
        draft = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryReadRequiredString(root, "topic", out var topic) ||
            !TryReadRequiredString(root, "summary", out var summary) ||
            !TryReadRequiredString(root, "conspect", out var conspect) ||
            !TryReadStringArray(root, "tasks", out var tasks) ||
            !TryReadStringArray(root, "keywords", out var keywords))
        {
            return false;
        }

        draft = new CardDraft
        {
            Topic = topic,
            Summary = summary,
            Conspect = conspect,
            Tasks = tasks,
            Keywords = keywords
        };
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
