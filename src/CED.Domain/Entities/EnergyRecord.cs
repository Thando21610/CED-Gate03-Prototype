using CED.Domain.Common;
using CED.Domain.Enums;

namespace CED.Domain.Entities;

public class EnergyRecord : Entity
{
    private EnergyRecord() { }

    public EnergyRecord(
        Guid submissionId,
        Guid commodityId,
        EnergyFlowType flowType,
        decimal quantity,
        string unit,
        ConversionFactor conversionFactor)
    {
        if (submissionId == Guid.Empty)
            throw new ArgumentException("Submission is required.");

        if (commodityId == Guid.Empty)
            throw new ArgumentException("Commodity is required.");

        if (!Enum.IsDefined(flowType))
            throw new ArgumentOutOfRangeException(nameof(flowType));

        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        if (string.IsNullOrWhiteSpace(unit))
            throw new ArgumentException("Unit is required.");

        ArgumentNullException.ThrowIfNull(conversionFactor);

        if (conversionFactor.CommodityId != commodityId)
            throw new ArgumentException("Conversion factor does not match the commodity.");

        if (!string.Equals(conversionFactor.FromUnit, unit.Trim(),
            StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Conversion factor does not match the energy unit.");

        SubmissionId = submissionId;
        CommodityId = commodityId;
        FlowType = flowType;
        Quantity = quantity;
        Unit = unit.Trim();
        ApplyConversionFactor(conversionFactor);
    }

    public Guid SubmissionId { get; private set; }

    public Guid CommodityId { get; private set; }

    public EnergyFlowType FlowType { get; private set; }

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public Guid ConversionFactorId { get; private set; }

    public decimal AppliedConversionFactor { get; private set; }

    public decimal EnergyTerajoules { get; private set; }

    public bool UsedIllustrativeFactor { get; private set; }

    public void UpdateQuantity(
        decimal quantity,
        ConversionFactor conversionFactor)
    {
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        ArgumentNullException.ThrowIfNull(conversionFactor);

        if (conversionFactor.CommodityId != CommodityId ||
            !string.Equals(conversionFactor.FromUnit, Unit,
            StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Conversion factor is incompatible with this energy record.");

        Quantity = quantity;
        ApplyConversionFactor(conversionFactor);
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    private void ApplyConversionFactor(ConversionFactor conversionFactor)
    {
        ConversionFactorId = conversionFactor.Id;
        AppliedConversionFactor = conversionFactor.FactorToTerajoules;
        EnergyTerajoules = conversionFactor.ConvertToTerajoules(Quantity);
        UsedIllustrativeFactor = conversionFactor.IsIllustrative;
    }
}
