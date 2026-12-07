using CED.Domain.Entities;

namespace CED.Domain.Tests;

public class AuditEventTests
{
    private static AuditEvent CreateAuditEvent(
        int? reportingYear = null) =>
        new(
            " user-123 ",
            " SubmissionApproved ",
            " EnergySubmission ",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            " DEMO-UTILITY ",
            reportingYear,
            " correlation-123 ",
            "{\"status\":\"UnderReview\"}",
            "{\"status\":\"Approved\"}");

    [Fact]
    public void NewAuditEvent_StoresAndTrimsAuditDetails()
    {
        var audit = CreateAuditEvent(2026);

        Assert.Equal("user-123", audit.ActorUserId);
        Assert.Equal("SubmissionApproved", audit.EventType);
        Assert.Equal("EnergySubmission", audit.EntityType);
        Assert.Equal("DEMO-UTILITY", audit.OrganisationCode);
        Assert.Equal(2026, audit.ReportingYear);
        Assert.Equal("correlation-123", audit.CorrelationId);
        Assert.Equal("{\"status\":\"UnderReview\"}", audit.BeforeState);
        Assert.Equal("{\"status\":\"Approved\"}", audit.AfterState);
    }

    [Fact]
    public void NewAuditEvent_RejectsEmptyActor()
    {
        Assert.Throws<ArgumentException>(() =>
            new AuditEvent(
                " ",
                "SubmissionApproved",
                "EnergySubmission",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewAuditEvent_RejectsEmptyEventType()
    {
        Assert.Throws<ArgumentException>(() =>
            new AuditEvent(
                "user-123",
                " ",
                "EnergySubmission",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewAuditEvent_RejectsEmptyEntityType()
    {
        Assert.Throws<ArgumentException>(() =>
            new AuditEvent(
                "user-123",
                "SubmissionApproved",
                " ",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewAuditEvent_RejectsEmptyEntityId()
    {
        Assert.Throws<ArgumentException>(() =>
            new AuditEvent(
                "user-123",
                "SubmissionApproved",
                "EnergySubmission",
                Guid.Empty,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewAuditEvent_RejectsDefaultTimestamp()
    {
        Assert.Throws<ArgumentException>(() =>
            new AuditEvent(
                "user-123",
                "SubmissionApproved",
                "EnergySubmission",
                Guid.NewGuid(),
                default));
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void NewAuditEvent_RejectsReportingYearOutsideSupportedRange(
        int reportingYear)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreateAuditEvent(reportingYear));
    }

    [Theory]
    [InlineData(2000)]
    [InlineData(2100)]
    public void NewAuditEvent_AcceptsReportingYearBoundaries(
        int reportingYear)
    {
        var audit = CreateAuditEvent(reportingYear);

        Assert.Equal(reportingYear, audit.ReportingYear);
    }

    [Fact]
    public void NewAuditEvent_AllowsMissingOptionalReportingYear()
    {
        var audit = CreateAuditEvent();

        Assert.Null(audit.ReportingYear);
    }
}
