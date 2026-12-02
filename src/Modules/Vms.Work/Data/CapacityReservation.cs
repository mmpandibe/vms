namespace Vms.Work.Data;

/// <summary>Units of a day that an assignment takes.</summary>
public sealed class CapacityReservation
{
    public Guid Id { get; set; }

    public Guid JobAssignmentId { get; set; }

    public Guid VendorId { get; set; }

    public required string ServiceCode { get; set; }

    public DateOnly WorkDate { get; set; }

    public decimal UnitsReserved { get; set; }
}
