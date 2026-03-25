using System.Text.Json;

namespace InputEnhancement.Core.LLM;

// 解析 OpenAI ChatCompletion API 返回结果的解析器
public sealed class OpenAIChatResponseParser : ILlmResponseParser
{
    public string? ExtractText(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        try
        {
            using var doc = JsonDocument.Parse(raw);

            if (!doc.RootElement.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0)
                return null;

            var first = choices[0];

            if (first.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content))
            {
                var s = content.GetString();

                if (!string.IsNullOrWhiteSpace(s))
                    return s;
            }

            // 兼容旧的 text completion
            if (first.TryGetProperty("text", out var text))
            {
                var s = text.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                    return s;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }
}