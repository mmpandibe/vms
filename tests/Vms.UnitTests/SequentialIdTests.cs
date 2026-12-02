using System.Data.SqlTypes;
using Vms.Shared;
using Xunit;

namespace Vms.UnitTests;

public class SequentialIdTests
{
    [Fact]
    public void Later_ids_sort_after_earlier_ids_the_way_SqlServer_sorts()
    {
        var start = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
        var ids = Enumerable.Range(0, 1000).Select(i => new SqlGuid(SequentialId.Create(start.AddMilliseconds(i)))).ToArray();
        for (var i = 1; i < ids.Length; i++)
        {
            Assert.True(ids[i - 1].CompareTo(ids[i]) < 0);
        }
    }

    [Fact]
    public void Ids_at_the_same_moment_differ()
    {
        var now = DateTimeOffset.UnixEpoch;
        Assert.Equal(1000, Enumerable.Range(0, 1000).Select(_ => SequentialId.Create(now)).Distinct().Count());
    }
}
