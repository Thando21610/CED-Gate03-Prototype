using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CED.Infrastructure.Persistence.Configurations;

public sealed class EnergySubmissionConfiguration : IEntityTypeConfiguration<EnergySubmission>
{
    public void Configure(EntityTypeBuilder<EnergySubmission> builder)
    {
        builder.ToTable("EnergySubmissions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.SubmissionReference)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.SubmittedAtUtc);
        builder.Property(x => x.ReviewStartedAtUtc);
        builder.Property(x => x.ApprovedAtUtc);

        builder.HasOne<Organisation>()
            .WithMany()
            .HasForeignKey(x => x.OrganisationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ReportingPeriod>()
            .WithMany()
            .HasForeignKey(x => x.ReportingPeriodId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.SubmittedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.SubmissionReference)
            .IsUnique();

        builder.HasIndex(x => new
        {
            x.OrganisationId,
            x.ReportingPeriodId,
            x.Status
        });

        builder.HasIndex(x => x.SubmittedAtUtc);
    }
}
