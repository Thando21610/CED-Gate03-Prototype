namespace CED.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();

    public DateTimeOffset CreatedAtUtc { get; protected set; } =
        DateTimeOffset.UtcNow;

    public DateTimeOffset? UpdatedAtUtc { get; protected set; }

    public void MarkUpdated(DateTimeOffset timestamp)
    {
        if (timestamp == default)
            throw new ArgumentException("Update timestamp is required.", nameof(timestamp));

        if (timestamp < CreatedAtUtc)
            throw new ArgumentOutOfRangeException(
                nameof(timestamp),
                "Update timestamp cannot be earlier than creation timestamp.");

        UpdatedAtUtc = timestamp;
    }
}
