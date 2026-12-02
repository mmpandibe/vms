namespace Vms.Contracts;

/// <summary>A number on the start page. IsAlert: above zero something is late.</summary>
public sealed record StartTile(string Label, int Count, string Path, int Order, bool IsAlert = false);

/// <summary>What a module shows on the start page of this person.</summary>
public interface IStartPart
{
    Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct);
}
