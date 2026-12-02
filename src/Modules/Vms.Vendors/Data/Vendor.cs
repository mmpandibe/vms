namespace Vms.Vendors.Data;

/// <summary>A registered freelancer or company.</summary>
public sealed class Vendor
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid SubjectId { get; set; }

    public Guid? UserId { get; set; }

    public required string VendorKind { get; set; }

    public required string CountryCode { get; set; }

    public required string Route { get; set; }

    public required string State { get; set; }

    public string? WorkTypeCode { get; set; }

    public decimal? ExperienceYears { get; set; }

    public bool IsAdultConfirmed { get; set; }

    public DateTime? RegisteredAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
