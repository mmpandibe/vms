using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vms.Integration.Domain;

/// <summary>What the call log keeps of a body. Only known codes stay readable, so that no name or text gets in.</summary>
public static class BodyMask
{
    private static readonly HashSet<string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        "externalId", "customerCode", "titleCode", "articleId", "service", "complexity", "amount", "unit", "dueDate", "priority", "allocation", "vendorCode", "code", "state", "key", "jobKey", "status", "type", "changedAt", "occurredAt", "eventId", "title",
    };

    public static string? Of(ReadOnlySpan<byte> body)
    {
        if (body.Length == 0)
        {
            return null;
        }

        try
        {
            var reader = new Utf8JsonReader(body);
            return JsonNode.Parse(ref reader) is JsonObject o ? Clean(o).ToJsonString() : "(not an object)";
        }
        catch (JsonException)
        {
            return "(not JSON)";
        }
    }

    private static JsonObject Clean(JsonObject from)
    {
        var to = new JsonObject();
        foreach (var (name, value) in from.Take(50))
        {
            if (!Codes.Contains(name))
            {
                to[name.Length > 40 ? "other" : name] = "***";
            }
            else if (value is JsonValue v && v.ToString() is { Length: <= 100 } text)
            {
                to[name] = text;
            }
            else
            {
                to[name] = "***";
            }
        }

        return to;
    }
}
