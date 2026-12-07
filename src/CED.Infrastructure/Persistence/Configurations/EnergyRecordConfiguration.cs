using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CED.Infrastructure.Persistence.Configurations;

public sealed class EnergyRecordConfiguration : IEntityTypeConfiguration<EnergyRecord>
{
    public void Configure(EntityTypeBuilder<EnergyRecord> builder)
    {
        builder.ToTable("EnergyRecords");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FlowType)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.Quantity)
            .HasPrecision(20, 6)
            .IsRequired();

        builder.Property(x => x.Unit)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.AppliedConversionFactor)
            .HasPrecision(20, 8)
            .IsRequired();

        builder.Property(x => x.EnergyTerajoules)
            .HasPrecision(24, 8)
            .IsRequired();

        builder.Property(x => x.UsedIllustrativeFactor)
            .IsRequired();

        builder.HasOne<EnergySubmission>()
            .WithMany()
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<EnergyCommodity>()
            .WithMany()
            .HasForeignKey(x => x.CommodityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ConversionFactor>()
            .WithMany()
            .HasForeignKey(x => x.ConversionFactorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SubmissionId, x.CommodityId });
        builder.HasIndex(x => x.FlowType);
    }
}
