using System.Globalization;
using System.Text.Json;
using Vms.Contracts;

namespace Vms.Assistant.Domain;

/// <summary>The answer of an agent is not trusted: wrong format fails, unknown fields and list items are dropped.</summary>
public static class AnswerCheck
{
    public static IReadOnlyList<SuggestedValue>? Read(Purpose purpose, string json, Func<string, IReadOnlyList<CodeItem>> lists)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(lists);
        if (json.Length > 50_000)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 6 });
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var result = new List<SuggestedValue>();
            foreach (var v in values.EnumerateArray())
            {
                if (v.ValueKind != JsonValueKind.Object || Text(v, "field") is not { } name || Text(v, "value") is not { } raw)
                {
                    return null;
                }

                var field = purpose.Output.SingleOrDefault(f => f.Name == name);
                if (field is null || result.Any(r => r.Field == name) || Clean(field, raw, lists) is not { Length: > 0 } value)
                {
                    continue;
                }

                var evidence = Text(v, "evidence") is { } e ? Line(e, 60) : null;
                var unsure = v.TryGetProperty("unsure", out var u) && u.ValueKind == JsonValueKind.True;
                result.Add(new SuggestedValue(name, value, evidence, unsure));
            }

            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static string? Clean(OutputField field, string raw, Func<string, IReadOnlyList<CodeItem>> lists)
    {
        // Whatever the agent repeats, restricted values do not come back in.
        var value = Line(Redaction.Clean(raw).Text.Replace(Redaction.Mark, string.Empty, StringComparison.Ordinal), field.MaxLength);
        if (field.IsNumber)
        {
            return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 70 ? n.ToString("0.#", CultureInfo.InvariantCulture) : null;
        }

        if (field.List is { } list)
        {
            var known = lists(list);
            return string.Join(", ", value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(p => known.FirstOrDefault(k => string.Equals(k.Code, p, StringComparison.OrdinalIgnoreCase))?.Code).OfType<string>().Distinct());
        }

        return value;
    }

    /// <summary>One line without control or invisible characters.</summary>
    private static string Line(string value, int max)
    {
        var text = string.Concat(value.Select(c => char.IsWhiteSpace(c) ? ' ' : c).Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format)).Trim();
        return text.Length > max ? text[..max].TrimEnd() : text;
    }
}
