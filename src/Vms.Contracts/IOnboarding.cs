namespace Vms.Contracts;

/// <summary>Route: adhoc, invited or direct. ShortForm: the vendor was asked no questions.</summary>
public sealed record NewApplication(string Service, string Route, Guid? UnitId, bool ShortForm, bool NeedsContract, bool NeedsBank);

public sealed record NewApplications(Guid VendorId, Guid SubjectId, Guid UserId, IReadOnlyCollection<NewApplication> Services, bool HoldForHr);

public interface IOnboarding
{
    /// <summary>Starts one application per service, in the running transaction.</summary>
    /// <summary>Services that already have an application are left as they are.</summary>
    Task StartAsync(NewApplications applications, CancellationToken ct);

    /// <summary>In the running transaction: applications with nothing left to do join the active roster. Gives their ids.</summary>
    Task<IReadOnlyCollection<Guid>> AdvanceAsync(Guid vendorId, Guid by, CancellationToken ct);

    /// <summary>After the transaction: tells the people concerned.</summary>
    Task AnnounceAsync(IReadOnlyCollection<Guid> joined, CancellationToken ct);

    /// <summary>The services of this vendor that were accepted.</summary>
    Task<IReadOnlyCollection<string>> AcceptedServicesAsync(Guid vendorId, CancellationToken ct);

    /// <summary>Whether an accepted service of this vendor asks for bank details.</summary>
    Task<bool> AsksBankAsync(Guid vendorId, CancellationToken ct);
}
