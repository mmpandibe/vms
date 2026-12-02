namespace Vms.Performance.Data;

/// <summary>One rating from 1 to 5.</summary>
public sealed class MicroRating
{
    public Guid Id { get; set; }

    public Guid RatingSetId { get; set; }

    public required string ParameterCode { get; set; }

    public byte Rating { get; set; }
}
