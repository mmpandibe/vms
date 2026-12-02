namespace Vms.Contracts;

/// <summary>What the signed-in person may do and see. Without a rule the answer is no.</summary>
public interface IPermissions
{
    Task<IReadOnlyCollection<string>> RolesAsync(Guid userId, CancellationToken ct);

    Task<bool> CanAsync(Guid userId, string action, CancellationToken ct);

    Task<IReadOnlyCollection<string>> ActionsAsync(Guid userId, CancellationToken ct);

    /// <summary>The access letter for a field or document: F, E, V, M, A, R or N. The widest one of the person's roles counts.</summary>
    Task<char> FieldAsync(Guid userId, string item, CancellationToken ct);

    /// <summary>The same for a screen.</summary>
    Task<char> ScreenAsync(Guid userId, string item, CancellationToken ct);
}
