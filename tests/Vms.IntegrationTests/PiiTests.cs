using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Database;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;
using Xunit;

namespace Vms.IntegrationTests;

public sealed class PiiTests(SqlFixture sql) : IClassFixture<SqlFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static PiiLocation Place(Guid subject, DataGroup group = DataGroup.Profile) =>
        new("test.Table", "ValueEnc", Guid.NewGuid(), subject, group);

    [Theory]
    [InlineData("asha.sample@example.test")]
    [InlineData("")]
    [InlineData("தமிழ் – naïve 日本語 🙂")]
    public async Task A_value_comes_back_unchanged(string value)
    {
        await using var scope = sql.Scope();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        var place = Place(Guid.NewGuid());
        Assert.Equal(value, await pii.UnprotectAsync(await pii.ProtectAsync(value, place, Ct), place, Ct));
    }

    [Fact]
    public async Task The_same_text_never_gives_the_same_bytes()
    {
        await using var scope = sql.Scope();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        var place = Place(Guid.NewGuid());
        var a = await pii.ProtectAsync("same", place, Ct);
        var b = await pii.ProtectAsync("same", place, Ct);
        Assert.False(a.Data.Span.SequenceEqual(b.Data.Span));
    }

    [Fact]
    public async Task A_moved_or_changed_value_cannot_be_read()
    {
        await using var scope = sql.Scope();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        var place = Place(Guid.NewGuid());
        var other = Guid.NewGuid();
        var value = await pii.ProtectAsync("secret", place, Ct);
        await pii.ProtectAsync("x", Place(other), Ct);
        foreach (var wrong in new[] { place with { RowId = Guid.NewGuid() }, place with { Column = "OtherEnc" }, place with { Table = "other.Table" }, place with { SubjectId = other } })
        {
            await Assert.ThrowsAsync<PiiUnavailableException>(() => pii.UnprotectAsync(value, wrong, Ct));
        }

        for (var i = 0; i < value.Data.Length; i++)
        {
            var bytes = value.Data.ToArray();
            bytes[i] ^= 1;
            await Assert.ThrowsAsync<PiiUnavailableException>(() => pii.UnprotectAsync(new EncryptedValue(bytes), place, Ct));
        }
    }

    [Fact]
    public async Task Destroying_a_key_makes_only_that_group_unreadable_for_good()
    {
        await using var scope = sql.Scope();
        var p = scope.ServiceProvider;
        var pii = p.GetRequiredService<IPiiProtector>();
        var subject = Guid.NewGuid();
        var profile = Place(subject);
        var finance = Place(subject, DataGroup.Finance);
        var name = await pii.ProtectAsync("Sample Person", profile, Ct);
        var bank = await pii.ProtectAsync("000123", finance, Ct);
        await p.GetRequiredService<ISubjectKeys>().DestroyAsync(subject, DataGroup.Profile, Guid.NewGuid(), null, Ct);
        var gone = await Assert.ThrowsAsync<PiiUnavailableException>(() => pii.UnprotectAsync(name, profile, Ct));
        Assert.True(gone.KeyDestroyed);
        Assert.Equal("000123", await pii.UnprotectAsync(bank, finance, Ct));
        await Assert.ThrowsAsync<PiiUnavailableException>(() => pii.ProtectAsync("again", profile, Ct));
        var keys = await SqlFixture.QueryAsync(sql.Keys, $"SELECT GroupCode FROM [keys].[SubjectKey] WHERE SubjectId='{subject}'");
        Assert.Equal("Finance", Assert.Single(keys)[0]);
        Assert.Single(await SqlFixture.QueryAsync(sql.Keys, $"SELECT Id FROM [keys].[DestroyLog] WHERE SubjectId='{subject}'"));
    }

    [Fact]
    public async Task Another_process_stops_reading_within_the_cache_time_after_destruction()
    {
        await using var otherProcess = sql.Build(new SameKey(sql), sql.Clock);
        var subject = Guid.NewGuid();
        var place = Place(subject);
        await using var scope = sql.Scope();
        var value = await scope.ServiceProvider.GetRequiredService<IPiiProtector>().ProtectAsync("secret", place, Ct);
        await using var second = otherProcess.CreateAsyncScope();
        var reader = second.ServiceProvider.GetRequiredService<IPiiProtector>();
        Assert.Equal("secret", await reader.UnprotectAsync(value, place, Ct));
        await scope.ServiceProvider.GetRequiredService<ISubjectKeys>().DestroyAsync(subject, DataGroup.Profile, Guid.NewGuid(), null, Ct);
        sql.Clock.Advance(KeyCache.Lifetime + TimeSpan.FromSeconds(1));
        await Assert.ThrowsAsync<PiiUnavailableException>(() => reader.UnprotectAsync(value, place, Ct));
    }

    [Fact]
    public async Task A_different_master_key_opens_nothing()
    {
        var place = Place(Guid.NewGuid());
        await using var scope = sql.Scope();
        var value = await scope.ServiceProvider.GetRequiredService<IPiiProtector>().ProtectAsync("secret", place, Ct);
        await using var thief = sql.Build(AesMasterKey.ForTests(), sql.Clock);
        await using var thiefScope = thief.CreateAsyncScope();
        await Assert.ThrowsAsync<PiiUnavailableException>(() => thiefScope.ServiceProvider.GetRequiredService<IPiiProtector>().UnprotectAsync(value, place, Ct));
    }

    [Fact]
    public async Task Requests_at_the_same_time_agree_on_one_key()
    {
        var subject = Guid.NewGuid();
        var ids = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var scope = sql.Scope();
            return (await scope.ServiceProvider.GetRequiredService<ISubjectKeys>().GetOrCreateAsync(subject, DataGroup.Contracts, Ct)).Id;
        }));
        Assert.Single(ids.Distinct());
    }

    [Fact]
    public async Task Fingerprints_match_the_same_value_and_hide_it()
    {
        await using var scope = sql.Scope();
        var f = scope.ServiceProvider.GetRequiredService<IFingerprints>();
        var a = await f.ComputeAsync(FingerprintField.Email, "Asha.Sample@Example.test", Ct);
        Assert.Equal(a, await f.ComputeAsync(FingerprintField.Email, " asha.sample@example.TEST ", Ct));
        Assert.NotEqual(a, await f.ComputeAsync(FingerprintField.Email, "other@example.test", Ct));
        Assert.NotEqual(a, await f.ComputeAsync(FingerprintField.Pan, "Asha.Sample@Example.test", Ct));
        Assert.Equal(await f.ComputeAsync(FingerprintField.Phone, "+91 00000-00001", Ct), await f.ComputeAsync(FingerprintField.Phone, "+910000000001", Ct));
        Assert.NotEqual(a, System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("ASHA.SAMPLE@EXAMPLE.TEST")));
    }

    [Fact]
    public async Task Saved_PII_is_nowhere_readable_in_either_database()
    {
        const string email = "zebra.unique.person@example.test";
        const string name = "Zebrina Uniquename";
        await using var scope = sql.Scope();
        var p = scope.ServiceProvider;
        var session = p.GetRequiredService<DbSession>();
        var db = p.GetRequiredService<IdentityDbContext>();
        var pii = p.GetRequiredService<IPiiProtector>();
        var userId = SequentialId.Create(DateTimeOffset.UtcNow);
        var subject = Guid.Empty;
        await session.RunAsync(
            async ct =>
            {
                subject = await p.GetRequiredService<ISubjects>().CreateAsync(SubjectType.Staff, ct);
                await session.JoinAsync(db, ct);
                db.Users.Add(new User
                {
                    Id = userId,
                    SubjectId = subject,
                    UserType = "Staff",
                    State = "Active",
                    EmailEnc = await pii.ProtectAsync(email, new PiiLocation("identity.User", "EmailEnc", userId, subject, DataGroup.Profile), ct),
                    EmailFp = await p.GetRequiredService<IFingerprints>().ComputeAsync(FingerprintField.Email, email, ct),
                    PasswordHash = "not set",
                    SecurityStamp = "x",
                    CreatedAt = DateTime.UtcNow,
                });
                db.StaffProfiles.Add(new StaffProfile
                {
                    UserId = userId,
                    SubjectId = subject,
                    NameEnc = await pii.ProtectAsync(name, new PiiLocation("identity.StaffProfile", "NameEnc", userId, subject, DataGroup.Profile), ct),
                });
                await db.SaveChangesAsync(ct);
                await p.GetRequiredService<IAuditLog>().WriteAsync(new AuditEvent("user.create", "identity.User", userId), ct);
            },
            Ct);

        var tables = 0;
        foreach (var connection in new[] { sql.Data, sql.Keys })
        {
            foreach (var table in await SqlFixture.QueryAsync(connection, "SELECT QUOTENAME(s.name)+'.'+QUOTENAME(t.name) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id"))
            {
                tables++;
                foreach (var cell in (await SqlFixture.QueryAsync(connection, "SELECT * FROM " + table[0])).SelectMany(r => r))
                {
                    var bytes = cell switch { byte[] b => b, string s => Encoding.Unicode.GetBytes(s), _ => [] };
                    foreach (var text in new[] { email, name, "Zebrina", "zebra.unique" })
                    {
                        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)));
                        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(text)));
                    }
                }
            }
        }

        Assert.True(tables > 25);
        await using var fresh = sql.Scope();
        var saved = await fresh.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.AsNoTracking().SingleAsync(u => u.Id == userId, Ct);
        Assert.Equal(email, await fresh.ServiceProvider.GetRequiredService<IPiiProtector>().UnprotectAsync(saved.EmailEnc, new PiiLocation("identity.User", "EmailEnc", userId, subject, DataGroup.Profile), Ct));
    }

    [Fact]
    public async Task Every_Enc_column_is_binary_and_every_Fp_column_has_32_bytes()
    {
        var columns = await SqlFixture.QueryAsync(sql.Data, "SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS WHERE COLUMN_NAME LIKE '%Enc' OR COLUMN_NAME LIKE '%Fp'");
        Assert.NotEmpty(columns);
        Assert.All(columns, c => Assert.Equal(((string)c[0]!).EndsWith("Enc", StringComparison.Ordinal) ? "varbinary" : "binary", c[1]));
        Assert.All(columns.Where(c => ((string)c[0]!).EndsWith("Fp", StringComparison.Ordinal)), c => Assert.Equal(32, c[2]));
    }

    [Fact]
    public async Task Readable_keys_count_up_without_gaps_or_repeats()
    {
        foreach (var prefix in Enumerable.Range(0, 15).Select(i => $"T{i}"))
        {
            var keys = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            {
                await using var scope = sql.Scope();
                var key = string.Empty;
                await scope.ServiceProvider.GetRequiredService<DbSession>().RunAsync(async ct => key = await scope.ServiceProvider.GetRequiredService<RecordKeys>().NextAsync(prefix, ct), Ct);
                return key;
            }));
            Assert.Equal(Enumerable.Range(1, 12).Select(i => $"{prefix}-{i}").Order(), keys.Order());
        }
    }

    [Theory]
    [InlineData(@"Server=.\SQLEXPRESS;Database=Npro", @"Server=.\SQLEXPRESS;Database=VMS_Keys_Dev")]
    [InlineData(@"Server=.\SQLEXPRESS;Database=VMS_Dev", @"Server=.\SQLEXPRESS;Database=master")]
    [InlineData(@"Server=elsewhere;Database=VMS_Dev", @"Server=.\SQLEXPRESS;Database=VMS_Keys_Dev")]
    public async Task The_database_tool_refuses_other_databases_and_computers(string data, string keys) =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.UpdateAsync(data, keys, Ct));

    /// <summary>The master key of the fixture, as a second process would have it.</summary>
    private sealed class SameKey(SqlFixture sql) : IMasterKey
    {
        private readonly IMasterKey key = sql.Scope().ServiceProvider.GetRequiredService<IMasterKey>();

        public int CurrentVersion => key.CurrentVersion;

        public string StoreCode => key.StoreCode;

        public byte[] Wrap(byte[] key, Guid keyId) => this.key.Wrap(key, keyId);

        public byte[] Unwrap(byte[] wrapped, Guid keyId, int version) => key.Unwrap(wrapped, keyId, version);
    }
}
