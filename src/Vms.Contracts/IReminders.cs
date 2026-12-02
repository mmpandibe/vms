namespace Vms.Contracts;

/// <summary>Reminders for work that waits. Each is sent once.</summary>
public interface IReminders
{
    /// <summary>Plans a reminder in the running transaction.</summary>
    Task PlanAsync(string rule, string recordType, Guid recordId, DateTime dueAt, CancellationToken ct);

    /// <summary>Cancels what is not sent yet, in the running transaction.</summary>
    Task CancelAsync(string recordType, Guid recordId, CancellationToken ct);
}

/// <summary>Knows what to send for a rule. Implemented by the module that planned it.</summary>
public interface IReminderSender
{
    bool Handles(string rule);

    Task SendAsync(string rule, Guid recordId, CancellationToken ct);
}
