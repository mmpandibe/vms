namespace Vms.Contracts;

/// <summary>A short plain-text email. It never contains passwords, bank details or identity documents.</summary>
public sealed record EmailMessage(string To, string Subject, string Text)
{
    public override string ToString() => "[email]";
}

public interface IEmails
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}
