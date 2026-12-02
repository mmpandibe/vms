using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Security.Data;
using Xunit;

namespace Vms.IntegrationTests;

public sealed class AuditTests : IAsyncLifetime
{
    private readonly SqlFixture sql = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => sql.InitializeAsync();

    public ValueTask DisposeAsync() => sql.DisposeAsync();

    [Fact]
    public async Task A_complete_chain_is_intact()
    {
        Assert.Equal(new AuditCheck(true, 0, null), await CheckAsync());
        await WriteAsync(20);
        Assert.Equal(new AuditCheck(true, 20, null), await CheckAsync());
    }

    [Theory]
    [InlineData("UPDATE [audit].[Entry] SET ResultCode='changed' WHERE EntryNo=5", 5)]
    [InlineData("UPDATE [audit].[Entry] SET EntryAt=DATEADD(minute,1,EntryAt) WHERE EntryNo=5", 5)]
    [InlineData("UPDATE [audit].[Entry] SET FieldGroups='' WHERE EntryNo=5", 5)]
    [InlineData("DELETE FROM [audit].[Entry] WHERE EntryNo=5", 6)]
    [InlineData("DELETE FROM [audit].[Entry] WHERE EntryNo=1", 2)]
    [InlineData("DELETE FROM [audit].[Entry] WHERE EntryNo>8", 9)]
    public async Task Changes_by_the_database_owner_are_found(string change, long problem)
    {
        await WriteAsync(10);
        Assert.True((await CheckAsync()).IsIntact);
        await SqlFixture.ExecuteAsync(sql.Data, change);
        var check = await CheckAsync();
        Assert.False(check.IsIntact);
        Assert.Equal(problem, check.FirstProblemAt);
    }

    [Fact]
    public async Task A_change_and_its_entry_are_saved_together_or_not_at_all()
    {
        await using var scope = sql.Scope();
        var session = scope.ServiceProvider.GetRequiredService<DbSession>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.RunAsync(
            async ct =>
            {
                await scope.ServiceProvider.GetRequiredService<ISubjects>().CreateAsync(SubjectType.Vendor, ct);
                await scope.ServiceProvider.GetRequiredService<IAuditLog>().WriteAsync(new AuditEvent("a", "b", null), ct);
                throw new InvalidOperationException("stop");
            },
            Ct));
        Assert.Equal(0, (await SqlFixture.QueryAsync(sql.Data, "SELECT COUNT(*) FROM [audit].[Entry]"))[0][0]);
        Assert.Equal(0, (await SqlFixture.QueryAsync(sql.Data, "SELECT COUNT(*) FROM [privacy].[Subject] WHERE SubjectType='Vendor'"))[0][0]);
        await WriteAsync(3);
        Assert.True((await CheckAsync()).IsIntact);
    }

    [Fact]
    public async Task Writing_outside_a_transaction_is_refused()
    {
        await using var scope = sql.Scope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IAuditLog>().WriteAsync(new AuditEvent("a", "b", null), Ct));
    }

    [Fact]
    public async Task Writers_at_the_same_time_keep_one_chain()
    {
        var watch = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => WriteAsync(25)));
        watch.Stop();
        TestContext.Current.SendDiagnosticMessage($"200 audited transactions from 8 writers: {watch.ElapsedMilliseconds} ms");
        Assert.Equal(new AuditCheck(true, 200, null), await CheckAsync());
    }

    [Theory]
    [InlineData("UPDATE [audit].[Entry] SET ResultCode='x'")]
    [InlineData("DELETE FROM [audit].[Entry]")]
    [InlineData("TRUNCATE TABLE [audit].[Entry]")]
    [InlineData("DROP TABLE [audit].[Entry]")]
    public async Task The_application_role_cannot_change_the_audit_log(string attempt)
    {
        await WriteAsync(1);
        var asApp = $"CREATE USER [t_app] WITHOUT LOGIN; ALTER ROLE [vms_app] ADD MEMBER [t_app]; EXECUTE AS USER='t_app'; {attempt};";
        await Assert.ThrowsAsync<SqlException>(() => SqlFixture.ExecuteAsync(sql.Data, asApp));
    }

    [Fact]
    public async Task The_application_role_can_write_and_read_where_it_must()
    {
        await WriteAsync(1);
        await SqlFixture.ExecuteAsync(sql.Data, "CREATE USER [t_app] WITHOUT LOGIN; ALTER ROLE [vms_app] ADD MEMBER [t_app]; EXECUTE AS USER='t_app'; SELECT * FROM [audit].[Entry]; DELETE FROM [privacy].[Subject]; REVERT;");
        await Assert.ThrowsAsync<SqlException>(() => SqlFixture.ExecuteAsync(sql.Keys, "CREATE USER [t_app] WITHOUT LOGIN; ALTER ROLE [vms_keys_app] ADD MEMBER [t_app]; EXECUTE AS USER='t_app'; DELETE FROM [keys].[DestroyLog];"));
    }

    private async Task WriteAsync(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await using var scope = sql.Scope();
            await scope.ServiceProvider.GetRequiredService<DbSession>().RunAsync(
                ct => scope.ServiceProvider.GetRequiredService<IAuditLog>().WriteAsync(new AuditEvent("test.action", "test.Record", Guid.NewGuid()) { ActorUserId = Guid.NewGuid(), CorrelationId = Guid.NewGuid() }, ct),
                Ct);
        }
    }

    private async Task<AuditCheck> CheckAsync()
    {
        await using var scope = sql.Scope();
        return await scope.ServiceProvider.GetRequiredService<IAuditLog>().CheckAsync(Ct);
    }
}
