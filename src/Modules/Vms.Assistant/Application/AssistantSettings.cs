namespace Vms.Assistant.Application;

public sealed class AssistantSettings
{
    /// <summary>Which agent serves a purpose, for example "AI-01" to "fake". A purpose that is not listed is off.</summary>
    public Dictionary<string, string> Agents { get; } = [];

    public int TimeLimitSeconds { get; set; } = 60;
}
