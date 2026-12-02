namespace Vms.Vendors.Data;

public sealed class QuestionnaireAnswer
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public required string QuestionCode { get; set; }

    public required string AnswerCode { get; set; }

    public DateTime AnsweredAt { get; set; }
}
