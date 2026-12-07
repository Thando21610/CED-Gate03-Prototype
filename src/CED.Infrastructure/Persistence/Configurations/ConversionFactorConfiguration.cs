using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CED.Infrastructure.Persistence.Configurations;

public sealed class ConversionFactorConfiguration : IEntityTypeConfiguration<ConversionFactor>
{
    public void Configure(EntityTypeBuilder<ConversionFactor> builder)
    {
        builder.ToTable("ConversionFactors");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FromUnit)
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.ToUnit)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(x => x.FactorToTerajoules)
            .HasPrecision(20, 8)
            .IsRequired();

        builder.Property(x => x.Source)
            .HasMaxLength(300)
            .IsRequired();

        builder.Property(x => x.EffectiveFrom)
            .IsRequired();

        builder.Property(x => x.IsIllustrative)
            .IsRequired();

        builder.HasOne<EnergyCommodity>()
            .WithMany()
            .HasForeignKey(x => x.CommodityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new
        {
            x.CommodityId,
            x.FromUnit,
            x.EffectiveFrom
        });

        builder.HasIndex(x => x.EffectiveTo);
    }
}
