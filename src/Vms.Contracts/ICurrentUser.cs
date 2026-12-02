namespace Vms.Contracts;

/// <summary>The signed-in person of this request.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }

    Guid SubjectId { get; }

    /// <summary>True when the person proved who they are a short time ago.</summary>
    bool IsRecent { get; }
}
