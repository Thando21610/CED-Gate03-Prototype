using CED.Domain.Common;

namespace CED.Domain.Entities;

public class EnergyCommodity : Entity
{
    private EnergyCommodity() { }

    public EnergyCommodity(string code, string name, string baseUnit)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Commodity code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Commodity name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(baseUnit))
            throw new ArgumentException("Base unit is required.", nameof(baseUnit));

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        BaseUnit = baseUnit.Trim();
        IsActive = true;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string BaseUnit { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
