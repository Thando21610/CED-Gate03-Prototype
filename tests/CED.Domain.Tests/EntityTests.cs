using CED.Domain.Common;

namespace CED.Domain.Tests;

public class EntityTests
{
    private sealed class TestEntity : Entity;

    [Fact]
    public void NewEntity_GeneratesUniqueId()
    {
        var first = new TestEntity();
        var second = new TestEntity();

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void NewEntity_SetsCreationTimestamp()
    {
        var beforeCreation = DateTimeOffset.UtcNow;

        var entity = new TestEntity();

        var afterCreation = DateTimeOffset.UtcNow;

        Assert.InRange(
            entity.CreatedAtUtc,
            beforeCreation,
            afterCreation);

        Assert.Null(entity.UpdatedAtUtc);
    }

    [Fact]
    public void MarkUpdated_RecordsUpdateTimestamp()
    {
        var entity = new TestEntity();
        var timestamp = entity.CreatedAtUtc.AddMinutes(5);

        entity.MarkUpdated(timestamp);

        Assert.Equal(timestamp, entity.UpdatedAtUtc);
    }

    [Fact]
    public void MarkUpdated_RejectsDefaultTimestamp()
    {
        var entity = new TestEntity();

        Assert.Throws<ArgumentException>(() =>
            entity.MarkUpdated(default));
    }

    [Fact]
    public void MarkUpdated_RejectsTimestampBeforeCreation()
    {
        var entity = new TestEntity();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            entity.MarkUpdated(entity.CreatedAtUtc.AddTicks(-1)));
    }
}
