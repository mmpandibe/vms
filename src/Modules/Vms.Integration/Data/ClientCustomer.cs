namespace Vms.Integration.Data;

/// <summary>A customer whose jobs a connected system may send.</summary>
public sealed class ClientCustomer
{
    public Guid Id { get; set; }

    public Guid ClientId { get; set; }

    public Guid CustomerId { get; set; }
}
