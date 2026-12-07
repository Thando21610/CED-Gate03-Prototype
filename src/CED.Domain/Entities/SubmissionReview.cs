using CED.Domain.Common;
using CED.Domain.Enums;

namespace CED.Domain.Entities;

public class SubmissionReview : Entity
{
    private SubmissionReview() { }

    public SubmissionReview(
        Guid submissionId,
        Guid reviewerId,
        ReviewDecision decision,
        string comments,
        DateTimeOffset reviewedAtUtc)
    {
        if (submissionId == Guid.Empty)
            throw new ArgumentException("Submission is required.");

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.");

        if (decision is not ReviewDecision.RequestCorrection
            and not ReviewDecision.RecommendApproval)
            throw new ArgumentException("Invalid reviewer decision.", nameof(decision));

        if (string.IsNullOrWhiteSpace(comments))
            throw new ArgumentException("Review comments are required.");

        if (reviewedAtUtc == default)
            throw new ArgumentException("Review timestamp is required.", nameof(reviewedAtUtc));

        SubmissionId = submissionId;
        ReviewerId = reviewerId;
        Decision = decision;
        Comments = comments.Trim();
        ReviewedAtUtc = reviewedAtUtc;
    }

    public Guid SubmissionId { get; private set; }

    public Guid ReviewerId { get; private set; }

    public ReviewDecision Decision { get; private set; }

    public string Comments { get; private set; } = string.Empty;

    public DateTimeOffset ReviewedAtUtc { get; private set; }
}
