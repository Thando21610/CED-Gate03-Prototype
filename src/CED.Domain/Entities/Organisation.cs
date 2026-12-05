using CED.Domain.Common;

namespace CED.Domain.Entities;

public class Organisation : Entity
{
    private Organisation() { }

    public Organisation(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Organisation code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Organisation name is required.", nameof(name));

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public void UpdateDetails(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Organisation name is required.", nameof(name));

        Name = name.Trim();
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Activate()
    {
        IsActive = true;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
