using CED.Domain.Common;
using CED.Domain.Enums;

namespace CED.Domain.Entities;

public class EnergySubmission : Entity
{
    private EnergySubmission() { }

    public EnergySubmission(
        string submissionReference,
        Guid organisationId,
        Guid reportingPeriodId,
        Guid submittedByUserId)
    {
        if (string.IsNullOrWhiteSpace(submissionReference))
            throw new ArgumentException("Submission reference is required.");

        if (organisationId == Guid.Empty)
            throw new ArgumentException("Organisation is required.");

        if (reportingPeriodId == Guid.Empty)
            throw new ArgumentException("Reporting period is required.");

        if (submittedByUserId == Guid.Empty)
            throw new ArgumentException("Submitting user is required.");

        SubmissionReference = submissionReference.Trim();
        OrganisationId = organisationId;
        ReportingPeriodId = reportingPeriodId;
        SubmittedByUserId = submittedByUserId;
        Status = SubmissionStatus.Draft;
    }

    public string SubmissionReference { get; private set; } = string.Empty;

    public Guid OrganisationId { get; private set; }

    public Guid ReportingPeriodId { get; private set; }

    public SubmissionStatus Status { get; private set; }

    public Guid SubmittedByUserId { get; private set; }

    public DateTimeOffset? SubmittedAtUtc { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewStartedAtUtc { get; private set; }

    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAtUtc { get; private set; }

    public void Submit(DateTimeOffset timestamp)
    {
        if (Status is not SubmissionStatus.Draft
            and not SubmissionStatus.CorrectionRequested)
            throw new InvalidOperationException("This submission cannot be submitted in its current state.");

        Status = Status == SubmissionStatus.Draft
            ? SubmissionStatus.Submitted
            : SubmissionStatus.Resubmitted;

        SubmittedAtUtc = timestamp;
        MarkUpdated(timestamp);
    }

    public void StartReview(Guid reviewerId, DateTimeOffset timestamp)
    {
        if (Status is not SubmissionStatus.Submitted
            and not SubmissionStatus.Resubmitted)
            throw new InvalidOperationException("Only submitted records can enter review.");

        if (reviewerId == Guid.Empty || reviewerId == SubmittedByUserId)
            throw new InvalidOperationException("The reviewer must be a different valid user.");

        ReviewedByUserId = reviewerId;
        ReviewStartedAtUtc = timestamp;
        Status = SubmissionStatus.UnderReview;
        MarkUpdated(timestamp);
    }

    public void RequestCorrection(Guid reviewerId, DateTimeOffset timestamp)
    {
        EnsureAssignedReviewer(reviewerId);

        if (Status != SubmissionStatus.UnderReview)
            throw new InvalidOperationException("Only submissions under review can be returned for correction.");

        Status = SubmissionStatus.CorrectionRequested;
        MarkUpdated(timestamp);
    }

    public void RecommendApproval(Guid reviewerId, DateTimeOffset timestamp)
    {
        EnsureAssignedReviewer(reviewerId);

        if (Status != SubmissionStatus.UnderReview)
            throw new InvalidOperationException("Only submissions under review can be recommended.");

        Status = SubmissionStatus.RecommendedForApproval;
        MarkUpdated(timestamp);
    }

    public void Approve(Guid approverId, DateTimeOffset timestamp)
    {
        if (Status != SubmissionStatus.RecommendedForApproval)
            throw new InvalidOperationException("Only recommended submissions can be approved.");

        if (approverId == Guid.Empty ||
            approverId == SubmittedByUserId ||
            approverId == ReviewedByUserId)
            throw new InvalidOperationException("The approver must be independent of the submitter and reviewer.");

        ApprovedByUserId = approverId;
        ApprovedAtUtc = timestamp;
        Status = SubmissionStatus.Approved;
        MarkUpdated(timestamp);
    }

    public void Reject(Guid approverId, DateTimeOffset timestamp)
    {
        if (Status != SubmissionStatus.RecommendedForApproval)
            throw new InvalidOperationException("Only recommended submissions can be rejected.");

        if (approverId == Guid.Empty ||
            approverId == SubmittedByUserId ||
            approverId == ReviewedByUserId)
            throw new InvalidOperationException("The approver must be independent of the submitter and reviewer.");

        ApprovedByUserId = approverId;
        ApprovedAtUtc = timestamp;
        Status = SubmissionStatus.Rejected;
        MarkUpdated(timestamp);
    }

    private void EnsureAssignedReviewer(Guid reviewerId)
    {
        if (reviewerId == Guid.Empty || reviewerId != ReviewedByUserId)
            throw new InvalidOperationException("Only the assigned reviewer can perform this action.");
    }
}
