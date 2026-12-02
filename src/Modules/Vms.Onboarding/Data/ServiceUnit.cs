namespace Vms.Onboarding.Data;

/// <summary>The business unit that normally reviews a service.</summary>
public sealed class ServiceUnit
{
    public required string ServiceCode { get; set; }

    public Guid BusinessUnitId { get; set; }
}
