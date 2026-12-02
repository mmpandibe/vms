using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Shared;

namespace Vms.Identity.Application;

/// <summary>Lets the passkey code of ASP.NET Core Identity use our tables. Details are encrypted; lookups use a hash.</summary>
public sealed class UserPasskeyStore(IdentityDbContext db, IPiiProtector pii, TimeProvider clock) : IUserPasskeyStore<User>
{
    public async Task AddOrUpdatePasskeyAsync(User user, UserPasskeyInfo passkey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(passkey);
        var hash = SHA256.HashData(passkey.CredentialId);
        var row = await db.MfaMethods.SingleOrDefaultAsync(m => m.UserId == user.Id && m.CredentialIdHash == hash, cancellationToken);
        if (row is null)
        {
            row = new MfaMethod { Id = SequentialId.Create(clock.GetUtcNow()), UserId = user.Id, SubjectId = user.SubjectId, Kind = MfaKind.Passkey, CredentialIdHash = hash, PublicKey = passkey.PublicKey, CreatedAt = clock.GetUtcNow().UtcDateTime };
            db.MfaMethods.Add(row);
        }
        else
        {
            row.LastUsedAt = clock.GetUtcNow().UtcDateTime;
        }

        var details = new Details(WebEncoders.Base64UrlEncode(passkey.CredentialId), passkey.SignCount, passkey.Transports, passkey.IsUserVerified, passkey.IsBackupEligible, passkey.IsBackedUp);
        row.SecretEnc = await pii.ProtectAsync(JsonSerializer.Serialize(details), Places.MfaSecret(row.Id, user.SubjectId), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IList<UserPasskeyInfo>> GetPasskeysAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var list = new List<UserPasskeyInfo>();
        foreach (var m in await db.MfaMethods.AsNoTracking().Where(m => m.UserId == user.Id && m.Kind == MfaKind.Passkey).ToListAsync(cancellationToken))
        {
            list.Add(await ReadAsync(m, cancellationToken));
        }

        return list;
    }

    public async Task<User?> FindByPasskeyIdAsync(byte[] credentialId, CancellationToken cancellationToken)
    {
        var hash = SHA256.HashData(credentialId);
        return await (from m in db.MfaMethods join u in db.Users on m.UserId equals u.Id where m.CredentialIdHash == hash select u).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<UserPasskeyInfo?> FindPasskeyAsync(User user, byte[] credentialId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var hash = SHA256.HashData(credentialId);
        var m = await db.MfaMethods.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user.Id && x.CredentialIdHash == hash, cancellationToken);
        return m is null ? null : await ReadAsync(m, cancellationToken);
    }

    public Task RemovePasskeyAsync(User user, byte[] credentialId, CancellationToken cancellationToken) => throw new NotSupportedException("Passkeys are removed by the Mfa service.");

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return Task.FromResult(user.Id.ToString("N"));
    }

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var id) ? await db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken) : null;

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => Task.FromResult<User?>(null);

    public void Dispose()
    {
        // The context belongs to the request.
    }

    private async Task<UserPasskeyInfo> ReadAsync(MfaMethod m, CancellationToken ct)
    {
        var d = JsonSerializer.Deserialize<Details>(await pii.UnprotectAsync(m.SecretEnc!, Places.MfaSecret(m.Id, m.SubjectId), ct))!;
        return new UserPasskeyInfo(WebEncoders.Base64UrlDecode(d.Id), m.PublicKey!, new DateTimeOffset(m.CreatedAt, TimeSpan.Zero), d.SignCount, d.Transports, d.Verified, d.Eligible, d.BackedUp, [], []);
    }

    private sealed record Details(string Id, uint SignCount, string[]? Transports, bool Verified, bool Eligible, bool BackedUp);
}
