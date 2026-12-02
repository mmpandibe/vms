namespace Vms.Onboarding.Data;

/// <summary>A rating from 1 to 5.</summary>
public sealed class AssessmentRating
{
    public Guid Id { get; set; }

    public Guid AssessmentId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ParameterCode { get; set; }

    public byte Rating { get; set; }
}
