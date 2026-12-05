using CED.Domain.Common;

namespace CED.Domain.Entities;

public class ConversionFactor : Entity
{
    private ConversionFactor() { }

    public ConversionFactor(
        Guid commodityId,
        string fromUnit,
        decimal factorToTerajoules,
        string source,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        bool isIllustrative = true)
    {
        if (commodityId == Guid.Empty)
            throw new ArgumentException("Commodity is required.", nameof(commodityId));

        if (string.IsNullOrWhiteSpace(fromUnit))
            throw new ArgumentException("Source unit is required.", nameof(fromUnit));

        if (factorToTerajoules <= 0)
            throw new ArgumentOutOfRangeException(nameof(factorToTerajoules));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Factor source is required.", nameof(source));

        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            throw new ArgumentException("Effective end date cannot precede start date.");

        CommodityId = commodityId;
        FromUnit = fromUnit.Trim();
        FactorToTerajoules = factorToTerajoules;
        Source = source.Trim();
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        IsIllustrative = isIllustrative;
    }

    public Guid CommodityId { get; private set; }

    public string FromUnit { get; private set; } = string.Empty;

    public string ToUnit { get; private set; } = "TJ";

    public decimal FactorToTerajoules { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsIllustrative { get; private set; }

    public bool IsEffectiveOn(DateOnly date)
    {
        return date >= EffectiveFrom &&
               (!EffectiveTo.HasValue || date <= EffectiveTo.Value);
    }

    public decimal ConvertToTerajoules(decimal quantity)
    {
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        return quantity * FactorToTerajoules;
    }
}
