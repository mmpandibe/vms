namespace Vms.Contracts;

public sealed record ReportTable(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>A default report of a module, already cut to what the reader may see. Reports hold counts and no names of people.</summary>
public interface IReport
{
    string Code { get; }

    string Name { get; }

    /// <summary>The right a reader needs.</summary>
    string Action { get; }

    Task<ReportTable> RunAsync(ICurrentUser me, DateOnly from, DateOnly to, CancellationToken ct);
}
