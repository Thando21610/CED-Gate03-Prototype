using CED.Domain.Entities;
using CED.Domain.Enums;

namespace CED.Domain.Tests;

public class SubmissionReviewTests
{
    [Theory]
    [InlineData(ReviewDecision.RequestCorrection)]
    [InlineData(ReviewDecision.RecommendApproval)]
    public void NewReview_AcceptsValidReviewerDecisions(ReviewDecision decision)
    {
        var reviewedAt = DateTimeOffset.UtcNow;

        var review = new SubmissionReview(
            Guid.NewGuid(),
            Guid.NewGuid(),
            decision,
            "Review completed.",
            reviewedAt);

        Assert.Equal(decision, review.Decision);
        Assert.Equal("Review completed.", review.Comments);
        Assert.Equal(reviewedAt, review.ReviewedAtUtc);
    }

    [Theory]
    [InlineData(ReviewDecision.None)]
    [InlineData(ReviewDecision.Approve)]
    [InlineData(ReviewDecision.Reject)]
    public void NewReview_RejectsDecisionsOutsideReviewerAuthority(
        ReviewDecision decision)
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.NewGuid(),
                Guid.NewGuid(),
                decision,
                "Review completed.",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewReview_RejectsUndefinedDecision()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.NewGuid(),
                Guid.NewGuid(),
                (ReviewDecision)99,
                "Review completed.",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewReview_RejectsEmptySubmissionId()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.Empty,
                Guid.NewGuid(),
                ReviewDecision.RecommendApproval,
                "Review completed.",
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewReview_RejectsEmptyReviewerId()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.NewGuid(),
                Guid.Empty,
                ReviewDecision.RecommendApproval,
                "Review completed.",
                DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NewReview_RejectsBlankComments(string comments)
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.NewGuid(),
                Guid.NewGuid(),
                ReviewDecision.RequestCorrection,
                comments,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void NewReview_TrimsComments()
    {
        var review = new SubmissionReview(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ReviewDecision.RequestCorrection,
            "  Please correct the reporting period.  ",
            DateTimeOffset.UtcNow);

        Assert.Equal(
            "Please correct the reporting period.",
            review.Comments);
    }

    [Fact]
    public void NewReview_RejectsDefaultReviewTimestamp()
    {
        Assert.Throws<ArgumentException>(() =>
            new SubmissionReview(
                Guid.NewGuid(),
                Guid.NewGuid(),
                ReviewDecision.RecommendApproval,
                "Review completed.",
                default));
    }
}
