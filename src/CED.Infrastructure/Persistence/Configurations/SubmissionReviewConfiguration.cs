using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CED.Infrastructure.Persistence.Configurations;

public sealed class SubmissionReviewConfiguration : IEntityTypeConfiguration<SubmissionReview>
{
    public void Configure(EntityTypeBuilder<SubmissionReview> builder)
    {
        builder.ToTable("SubmissionReviews");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Decision)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.Comments)
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(x => x.ReviewedAtUtc)
            .IsRequired();

        builder.HasOne<EnergySubmission>()
            .WithMany()
            .HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ReviewerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SubmissionId, x.ReviewedAtUtc });
        builder.HasIndex(x => x.ReviewerId);
    }
}
