namespace Vms.Onboarding.Data;

/// <summary>A test of a business unit for a service. It contains no personal data.</summary>
public sealed class TestFile
{
    public Guid Id { get; set; }

    public required string ServiceCode { get; set; }

    public Guid BusinessUnitId { get; set; }

    public required string Name { get; set; }

    public Guid DocumentId { get; set; }

    public int VersionNo { get; set; }

    public int AttemptCount { get; set; }

    public DateTime ActiveFrom { get; set; }

    public DateTime? RetiredAt { get; set; }
}
