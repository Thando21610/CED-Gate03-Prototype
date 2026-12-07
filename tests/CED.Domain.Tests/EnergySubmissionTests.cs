using CED.Domain.Entities;
using CED.Domain.Enums;

namespace CED.Domain.Tests;

public class EnergySubmissionTests
{
    private static EnergySubmission CreateSubmission() =>
        new("CED-2026-0001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void NewSubmission_StartsAsDraft()
    {
        var submission = CreateSubmission();

        Assert.Equal(SubmissionStatus.Draft, submission.Status);
    }

    [Fact]
    public void Submit_ChangesDraftToSubmitted()
    {
        var submission = CreateSubmission();

        submission.Submit(DateTimeOffset.UtcNow);

        Assert.Equal(SubmissionStatus.Submitted, submission.Status);
    }

    [Fact]
    public void Reviewer_CannotReviewOwnSubmission()
    {
        var submission = CreateSubmission();
        submission.Submit(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            submission.StartReview(submission.SubmittedByUserId, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AssignedReviewer_CanRequestCorrection()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(reviewerId, DateTimeOffset.UtcNow);
        submission.RequestCorrection(reviewerId, DateTimeOffset.UtcNow);

        Assert.Equal(SubmissionStatus.CorrectionRequested, submission.Status);
    }

    [Fact]
    public void CorrectedSubmission_CanBeResubmitted()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(reviewerId, DateTimeOffset.UtcNow);
        submission.RequestCorrection(reviewerId, DateTimeOffset.UtcNow);
        submission.Submit(DateTimeOffset.UtcNow);

        Assert.Equal(SubmissionStatus.Resubmitted, submission.Status);
    }

    [Fact]
    public void IndependentApprover_CanApproveRecommendedSubmission()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();
        var approverId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(reviewerId, DateTimeOffset.UtcNow);
        submission.RecommendApproval(reviewerId, DateTimeOffset.UtcNow);
        submission.Approve(approverId, DateTimeOffset.UtcNow);

        Assert.Equal(SubmissionStatus.Approved, submission.Status);
        Assert.Equal(approverId, submission.ApprovedByUserId);
    }

    [Fact]
    public void Reviewer_CannotApproveOwnRecommendation()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(reviewerId, DateTimeOffset.UtcNow);
        submission.RecommendApproval(reviewerId, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            submission.Approve(reviewerId, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void DraftSubmission_CannotBeApproved()
    {
        var submission = CreateSubmission();

        Assert.Throws<InvalidOperationException>(() =>
            submission.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void StartReview_RecordsReviewStartedTimestamp()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();
        var submittedAt = submission.CreatedAtUtc.AddMinutes(1);
        var reviewStartedAt = submittedAt.AddMinutes(1);

        submission.Submit(submittedAt);
        submission.StartReview(reviewerId, reviewStartedAt);

        Assert.Equal(reviewStartedAt, submission.ReviewStartedAtUtc);
}

    [Fact]
    public void EmptyApprover_CannotApproveSubmission()
    {
        var submission = CreateSubmission();
        var reviewerId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(reviewerId, DateTimeOffset.UtcNow);
        submission.RecommendApproval(reviewerId, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            submission.Approve(Guid.Empty, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void UnassignedReviewer_CannotRequestCorrection()
    {
        var submission = CreateSubmission();
        var assignedReviewerId = Guid.NewGuid();

        submission.Submit(DateTimeOffset.UtcNow);
        submission.StartReview(assignedReviewerId, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            submission.RequestCorrection(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void DraftSubmission_CannotStartReview()
    {
        var submission = CreateSubmission();

        Assert.Throws<InvalidOperationException>(() =>
            submission.StartReview(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
