using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CED.Infrastructure.Persistence;

public sealed class CEDDbContext(DbContextOptions<CEDDbContext> options)
    : DbContext(options)
{
    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<ReportingPeriod> ReportingPeriods => Set<ReportingPeriod>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<OrganisationUserAssignment> OrganisationUserAssignments =>
        Set<OrganisationUserAssignment>();
    public DbSet<EnergyCommodity> EnergyCommodities => Set<EnergyCommodity>();
    public DbSet<ConversionFactor> ConversionFactors => Set<ConversionFactor>();
    public DbSet<EnergySubmission> EnergySubmissions => Set<EnergySubmission>();
    public DbSet<EnergyRecord> EnergyRecords => Set<EnergyRecord>();
    public DbSet<SubmissionReview> SubmissionReviews => Set<SubmissionReview>();
    public DbSet<DocumentRecord> DocumentRecords => Set<DocumentRecord>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CEDDbContext).Assembly);
    }
}
