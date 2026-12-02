namespace Vms.Contracts;

public sealed record SignUpDetails(string Kind, string? CompanyName, string Country);

/// <summary>What a freelancer or vendor gave when the account was made.</summary>
public interface ISignUpDetails
{
    Task<SignUpDetails?> FindAsync(Guid userId, CancellationToken ct);
}
