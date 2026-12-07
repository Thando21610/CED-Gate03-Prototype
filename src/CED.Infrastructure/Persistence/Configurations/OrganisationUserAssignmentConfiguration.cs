using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CED.Infrastructure.Persistence.Configurations;

public sealed class OrganisationUserAssignmentConfiguration
    : IEntityTypeConfiguration<OrganisationUserAssignment>
{
    public void Configure(EntityTypeBuilder<OrganisationUserAssignment> builder)
    {
        builder.ToTable("OrganisationUserAssignments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserAccountId)
            .IsRequired();

        builder.Property(x => x.OrganisationId)
            .IsRequired();

        builder.Property(x => x.Role)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.UserAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Organisation>()
            .WithMany()
            .HasForeignKey(x => x.OrganisationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.UserAccountId, x.OrganisationId })
            .IsUnique();

        builder.HasIndex(x => new { x.OrganisationId, x.Role, x.IsActive });
    }
}
