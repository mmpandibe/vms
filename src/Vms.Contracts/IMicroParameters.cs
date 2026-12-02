namespace Vms.Contracts;

/// <summary>A process of a service and what is rated in it, from 1 to 5 (Appendix 7).</summary>
public sealed record RatedProcess(string Code, string Name, IReadOnlyList<CodeItem> Parameters);

public interface IMicroParameters
{
    /// <summary>Empty when the document names no parameters for the service.</summary>
    IReadOnlyList<RatedProcess> For(string service);
}
