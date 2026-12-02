using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vms.Identity.Domain;

namespace Vms.Identity.Application;

/// <summary>Salted, slow password hashes from ASP.NET Core Identity (PBKDF2, HMAC-SHA-512).</summary>
internal sealed class Passwords
{
    public const int Iterations = 220_000;
    private static readonly object Nobody = new();
    private readonly PasswordHasher<object> hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));
    private readonly string dummy;

    public Passwords() => dummy = Hash(Guid.NewGuid().ToString());

    public string Hash(string password) => hasher.HashPassword(Nobody, PasswordRules.Normalize(password));

    /// <summary>Takes the same time when there is no account.</summary>
    public bool Check(string? hash, string password, out bool needsNewHash)
    {
        var result = hasher.VerifyHashedPassword(Nobody, hash ?? dummy, PasswordRules.Normalize(password));
        needsNewHash = result == PasswordVerificationResult.SuccessRehashNeeded;
        return hash is not null && result != PasswordVerificationResult.Failed;
    }
}
