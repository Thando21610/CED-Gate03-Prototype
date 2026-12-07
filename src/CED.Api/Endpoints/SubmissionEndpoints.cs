using System.Security.Claims;
using CED.Domain.Entities;
using CED.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CED.Api.Endpoints;

public static class SubmissionEndpoints
{
    public static IEndpointRouteBuilder MapSubmissionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var submissions = endpoints.MapGroup("/api/submissions")
            .WithTags("Energy submissions");

        submissions.MapGet("/mine", GetMineAsync)
            .RequireAuthorization("ProviderOnly");
        submissions.MapPost("/", CreateAsync)
            .RequireAuthorization("ProviderOnly");
        submissions.MapGet("/{submissionId:guid}/records", GetProviderRecordsAsync)
            .RequireAuthorization("ProviderOnly");
        submissions.MapPut("/{submissionId:guid}/records", UpdateCorrectionRecordsAsync)
            .RequireAuthorization("ProviderOnly");
        submissions.MapPost("/{submissionId:guid}/submit", SubmitAsync)
            .RequireAuthorization("ProviderOnly");

        var reviews = endpoints.MapGroup("/api/reviews")
            .WithTags("Reviews")
            .RequireAuthorization("ReviewTeam");

        reviews.MapGet("/queue", GetReviewQueueAsync);
        reviews.MapGet("/{submissionId:guid}/records", GetReviewRecordsAsync);
        reviews.MapPost("/{submissionId:guid}/start", StartReviewAsync);
        reviews.MapPost("/{submissionId:guid}/decision", ReviewDecisionAsync);

        var approvals = endpoints.MapGroup("/api/approvals")
            .WithTags("Approvals")
            .RequireAuthorization("ApproverOnly");

        approvals.MapGet("/queue", GetApprovalQueueAsync);
        approvals.MapGet("/{submissionId:guid}/records", GetApprovalRecordsAsync);
        approvals.MapPost("/{submissionId:guid}/decision", ApprovalDecisionAsync);

        endpoints.MapGet("/api/reference-data", GetReferenceDataAsync)
            .WithTags("Reference data")
            .RequireAuthorization();

        endpoints.MapGet("/api/admin/overview", GetAdminOverviewAsync)
            .WithTags("Administration")
            .RequireAuthorization("AdministratorOnly");

        return endpoints;
    }

    private static async Task<IResult> GetMineAsync(
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var userId, out var organisationId))
            return Results.Unauthorized();

        var items = await (
            from submission in db.Set<EnergySubmission>()
            join period in db.Set<ReportingPeriod>()
                on submission.ReportingPeriodId equals period.Id
            where submission.OrganisationId == organisationId &&
                  submission.SubmittedByUserId == userId
            select new SubmissionListItem(
                submission.Id,
                submission.ReportingPeriodId,
                submission.SubmissionReference,
                submission.Status.ToString(),
                period.Year,
                submission.SubmittedAtUtc,
                db.Set<EnergyRecord>().Count(record => record.SubmissionId == submission.Id)))
            .ToListAsync(cancellationToken);

        var rejectionReasons = new Dictionary<Guid, string?>();
        if (items.Count > 0)
        {
            var submissionIds = items.Select(item => item.Id).ToArray();
            var rejectionEvents = await db.Set<AuditEvent>()
                .Where(audit => audit.EntityType == nameof(EnergySubmission) &&
                                audit.EventType == "SubmissionRejected" &&
                                submissionIds.Contains(audit.EntityId))
                .Select(audit => new { audit.EntityId, audit.AfterState, audit.OccurredAtUtc })
                .ToListAsync(cancellationToken);

            rejectionReasons = rejectionEvents
                .GroupBy(audit => audit.EntityId)
                .ToDictionary(
                    group => group.Key,
                    group => group.OrderByDescending(audit => audit.OccurredAtUtc).First().AfterState);

        }

        var providerItems = items.Select(item => new ProviderSubmissionListItem(
            item.Id,
            item.ReportingPeriodId,
            item.Reference,
            item.Status,
            item.ReportingYear,
            item.SubmittedAtUtc,
            item.RecordCount,
            rejectionReasons.GetValueOrDefault(item.Id))).ToList();

        return Results.Ok(providerItems.OrderByDescending(x => x.SubmittedAtUtc ?? DateTimeOffset.MinValue));
    }

    private static async Task<IResult> CreateAsync(
        CreateSubmissionRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var userId, out var organisationId))
            return Results.Unauthorized();

        var errors = new Dictionary<string, string[]>();

        if (request.ReportingPeriodId == Guid.Empty)
            errors["reportingPeriodId"] = ["Choose a reporting period."];

        if (request.Records is null || request.Records.Count == 0)
            errors["records"] = ["Add at least one energy record."];

        if (request.Records is { Count: > 100 })
            errors["records"] = ["A submission can contain up to 100 energy records."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var period = await db.Set<ReportingPeriod>()
            .SingleOrDefaultAsync(
                x => x.Id == request.ReportingPeriodId && x.IsOpen,
                cancellationToken);

        if (period is null)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["reportingPeriodId"] = ["The selected reporting period is unavailable or closed."]
            });

        var validatedRecords = new List<(Guid CommodityId, EnergyFlowType FlowType, EnergyRecordInput Input, ConversionFactor Factor)>();
        foreach (var input in request.Records!)
        {
            if (input.CommodityId == Guid.Empty ||
                string.IsNullOrWhiteSpace(input.Unit) ||
                input.Quantity <= 0 ||
                !Enum.TryParse<EnergyFlowType>(input.FlowType, true, out var flowType) ||
                !Enum.IsDefined(flowType))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = ["Check each energy record's commodity, flow type, quantity and unit."]
                });
            }

            var commodity = await db.Set<EnergyCommodity>()
                .SingleOrDefaultAsync(
                    x => x.Id == input.CommodityId && x.IsActive,
                    cancellationToken);

            if (commodity is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = ["One of the selected energy commodities is unavailable."]
                });
            }

            var unit = input.Unit.Trim();
            var factor = await db.Set<ConversionFactor>()
                .Where(x => x.CommodityId == commodity.Id &&
                            x.FromUnit == unit &&
                            x.EffectiveFrom <= period.EndDate &&
                            (!x.EffectiveTo.HasValue || x.EffectiveTo >= period.StartDate))
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (factor is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = [$"No approved conversion factor is configured for {commodity.Name} ({unit}) in this reporting period."]
                });
            }

            validatedRecords.Add((commodity.Id, flowType, input, factor));
        }

        var now = DateTimeOffset.UtcNow;
        var reference = $"CED-{period.Year}-{Guid.NewGuid():N}";
        var submission = new EnergySubmission(
            reference,
            organisationId,
            period.Id,
            userId);

        db.Set<EnergySubmission>().Add(submission);

        foreach (var record in validatedRecords)
        {
            db.Set<EnergyRecord>().Add(new EnergyRecord(
                submission.Id,
                record.CommodityId,
                record.FlowType,
                record.Input.Quantity,
                record.Input.Unit,
                record.Factor));
        }

        db.Set<AuditEvent>().Add(new AuditEvent(
            userId.ToString(),
            "SubmissionDraftCreated",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Created(
            $"/api/submissions/{submission.Id}",
            new { submission.Id, submission.SubmissionReference, status = submission.Status.ToString() });
    }

    private static async Task<IResult> SubmitAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var userId, out var organisationId))
            return Results.Unauthorized();

        var submission = await db.Set<EnergySubmission>()
            .SingleOrDefaultAsync(
                x => x.Id == submissionId &&
                     x.OrganisationId == organisationId &&
                     x.SubmittedByUserId == userId,
                cancellationToken);

        if (submission is null)
            return Results.NotFound();

        if (!await db.Set<EnergyRecord>()
            .AnyAsync(x => x.SubmissionId == submissionId, cancellationToken))
        {
            return Results.Conflict(new { message = "Add at least one energy record before submitting." });
        }

        if (submission.Status is not SubmissionStatus.Draft and not SubmissionStatus.CorrectionRequested)
            return Results.Conflict(new { message = "This submission is not ready to be submitted." });

        var now = DateTimeOffset.UtcNow;
        submission.Submit(now);
        db.Set<AuditEvent>().Add(new AuditEvent(
            userId.ToString(),
            "SubmissionSubmitted",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { submission.Id, status = submission.Status.ToString(), submission.SubmittedAtUtc });
    }

    private static async Task<IResult> GetReviewQueueAsync(
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var reviewerId, out var organisationId))
            return Results.Unauthorized();

        var items = await (
            from submission in db.Set<EnergySubmission>()
            join period in db.Set<ReportingPeriod>()
                on submission.ReportingPeriodId equals period.Id
            where submission.OrganisationId == organisationId &&
                  submission.SubmittedByUserId != reviewerId &&
                  ((submission.Status == SubmissionStatus.Submitted ||
                    submission.Status == SubmissionStatus.Resubmitted) ||
                   (submission.Status == SubmissionStatus.UnderReview &&
                    submission.ReviewedByUserId == reviewerId))
            select new SubmissionListItem(
                submission.Id,
                submission.ReportingPeriodId,
                submission.SubmissionReference,
                submission.Status.ToString(),
                period.Year,
                submission.SubmittedAtUtc,
                db.Set<EnergyRecord>().Count(record => record.SubmissionId == submission.Id)))
            .ToListAsync(cancellationToken);

        return Results.Ok(items.OrderBy(x => x.SubmittedAtUtc));
    }

    private static async Task<IResult> GetProviderRecordsAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var userId, out var organisationId))
            return Results.Unauthorized();

        var ownsSubmission = await db.Set<EnergySubmission>()
            .AnyAsync(x => x.Id == submissionId &&
                           x.OrganisationId == organisationId &&
                           x.SubmittedByUserId == userId,
                cancellationToken);

        return ownsSubmission
            ? await GetRecordsAsync(submissionId, context, db, cancellationToken)
            : Results.NotFound();
    }

    private static async Task<IResult> UpdateCorrectionRecordsAsync(
        Guid submissionId,
        CreateSubmissionRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var userId, out var organisationId))
            return Results.Unauthorized();

        if (request.Records is null || request.Records.Count == 0 || request.Records.Count > 100)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["records"] = ["Add between 1 and 100 valid energy records."]
            });

        var submission = await db.Set<EnergySubmission>()
            .SingleOrDefaultAsync(x => x.Id == submissionId &&
                                       x.OrganisationId == organisationId &&
                                       x.SubmittedByUserId == userId,
                cancellationToken);

        if (submission is null)
            return Results.NotFound();

        if (submission.Status != SubmissionStatus.CorrectionRequested)
            return Results.Conflict(new { message = "Only submissions returned for correction can be edited." });

        var period = await db.Set<ReportingPeriod>()
            .SingleOrDefaultAsync(x => x.Id == submission.ReportingPeriodId, cancellationToken);

        if (period is null)
            return Results.Conflict(new { message = "The reporting period for this submission is unavailable." });

        var validatedRecords = new List<(Guid CommodityId, EnergyFlowType FlowType, EnergyRecordInput Input, ConversionFactor Factor)>();
        foreach (var input in request.Records)
        {
            if (input.CommodityId == Guid.Empty ||
                string.IsNullOrWhiteSpace(input.Unit) ||
                input.Quantity <= 0 ||
                !Enum.TryParse<EnergyFlowType>(input.FlowType, true, out var flowType) ||
                !Enum.IsDefined(flowType))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = ["Check each energy record's commodity, flow type, quantity and unit."]
                });
            }

            var commodity = await db.Set<EnergyCommodity>()
                .SingleOrDefaultAsync(x => x.Id == input.CommodityId && x.IsActive, cancellationToken);

            if (commodity is null)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = ["One of the selected energy commodities is unavailable."]
                });

            var unit = input.Unit.Trim();
            var factor = await db.Set<ConversionFactor>()
                .Where(x => x.CommodityId == commodity.Id &&
                            x.FromUnit == unit &&
                            x.EffectiveFrom <= period.EndDate &&
                            (!x.EffectiveTo.HasValue || x.EffectiveTo >= period.StartDate))
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken);

            if (factor is null)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["records"] = [$"No conversion factor is configured for {commodity.Name} ({unit}) in this reporting period."]
                });

            validatedRecords.Add((commodity.Id, flowType, input, factor));
        }

        var existingRecords = await db.Set<EnergyRecord>()
            .Where(x => x.SubmissionId == submissionId)
            .ToListAsync(cancellationToken);
        db.RemoveRange(existingRecords);

        foreach (var record in validatedRecords)
        {
            db.Set<EnergyRecord>().Add(new EnergyRecord(
                submission.Id,
                record.CommodityId,
                record.FlowType,
                record.Input.Quantity,
                record.Input.Unit,
                record.Factor));
        }

        var now = DateTimeOffset.UtcNow;
        db.Set<AuditEvent>().Add(new AuditEvent(
            userId.ToString(),
            "SubmissionCorrectionsUpdated",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { submission.Id, status = submission.Status.ToString() });
    }

    private static Task<IResult> GetReviewRecordsAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken) =>
        GetRecordsAsync(submissionId, context, db, cancellationToken);

    private static Task<IResult> GetApprovalRecordsAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken) =>
        GetRecordsAsync(submissionId, context, db, cancellationToken);

    private static async Task<IResult> GetRecordsAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(context.User.FindFirstValue("organisation_id"), out var organisationId))
            return Results.Unauthorized();

        var exists = await db.Set<EnergySubmission>()
            .AnyAsync(x => x.Id == submissionId && x.OrganisationId == organisationId, cancellationToken);

        if (!exists)
            return Results.NotFound();

        var records = await db.Set<EnergyRecord>()
            .Where(x => x.SubmissionId == submissionId)
            .Join(
                db.Set<EnergyCommodity>(),
                record => record.CommodityId,
                commodity => commodity.Id,
                (record, commodity) => new EnergyRecordDetails(
                    record.CommodityId,
                    commodity.Name,
                    record.FlowType.ToString(),
                    record.Quantity,
                    record.Unit,
                    record.EnergyTerajoules,
                    record.UsedIllustrativeFactor))
            .ToListAsync(cancellationToken);

        return Results.Ok(records);
    }

    private static async Task<IResult> StartReviewAsync(
        Guid submissionId,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var reviewerId, out var organisationId))
            return Results.Unauthorized();

        var submission = await db.Set<EnergySubmission>()
            .SingleOrDefaultAsync(
                x => x.Id == submissionId && x.OrganisationId == organisationId,
                cancellationToken);

        if (submission is null)
            return Results.NotFound();

        if (submission.SubmittedByUserId == reviewerId)
            return Results.Forbid();

        if (submission.Status is not SubmissionStatus.Submitted and not SubmissionStatus.Resubmitted)
            return Results.Conflict(new { message = "This submission is no longer waiting for review." });

        var now = DateTimeOffset.UtcNow;
        submission.StartReview(reviewerId, now);
        db.Set<AuditEvent>().Add(new AuditEvent(
            reviewerId.ToString(),
            "ReviewStarted",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { submission.Id, status = submission.Status.ToString() });
    }

    private static async Task<IResult> ReviewDecisionAsync(
        Guid submissionId,
        ReviewRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var reviewerId, out var organisationId))
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Comments) || request.Comments.Length > 4000)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["comments"] = ["Enter review comments (up to 4,000 characters)."]
            });

        var submission = await db.Set<EnergySubmission>()
            .SingleOrDefaultAsync(
                x => x.Id == submissionId &&
                     x.OrganisationId == organisationId &&
                     x.ReviewedByUserId == reviewerId,
                cancellationToken);

        if (submission is null)
            return Results.NotFound();

        if (submission.Status != SubmissionStatus.UnderReview)
            return Results.Conflict(new { message = "This submission is not awaiting your review decision." });

        if (!Enum.TryParse<ReviewDecision>(request.Decision, true, out var decision) ||
            decision is not ReviewDecision.RequestCorrection and not ReviewDecision.RecommendApproval)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["decision"] = ["Choose RequestCorrection or RecommendApproval."]
            });
        }

        var now = DateTimeOffset.UtcNow;

        if (decision == ReviewDecision.RequestCorrection)
            submission.RequestCorrection(reviewerId, now);
        else
            submission.RecommendApproval(reviewerId, now);

        db.Set<SubmissionReview>().Add(new SubmissionReview(
            submission.Id,
            reviewerId,
            decision,
            request.Comments,
            now));

        db.Set<AuditEvent>().Add(new AuditEvent(
            reviewerId.ToString(),
            decision == ReviewDecision.RequestCorrection
                ? "CorrectionRequested"
                : "ApprovalRecommended",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { submission.Id, status = submission.Status.ToString() });
    }

    private static async Task<IResult> GetApprovalQueueAsync(
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var approverId, out var organisationId))
            return Results.Unauthorized();

        var items = await (
            from submission in db.Set<EnergySubmission>()
            join period in db.Set<ReportingPeriod>()
                on submission.ReportingPeriodId equals period.Id
            where submission.OrganisationId == organisationId &&
                  submission.Status == SubmissionStatus.RecommendedForApproval &&
                  submission.SubmittedByUserId != approverId &&
                  submission.ReviewedByUserId != approverId
            select new SubmissionListItem(
                submission.Id,
                submission.ReportingPeriodId,
                submission.SubmissionReference,
                submission.Status.ToString(),
                period.Year,
                submission.SubmittedAtUtc,
                db.Set<EnergyRecord>().Count(record => record.SubmissionId == submission.Id)))
            .ToListAsync(cancellationToken);

        return Results.Ok(items.OrderBy(x => x.SubmittedAtUtc));
    }

    private static async Task<IResult> ApprovalDecisionAsync(
        Guid submissionId,
        ApprovalRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var approverId, out var organisationId))
            return Results.Unauthorized();

        if (!string.Equals(request.Decision, "Approve", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.Decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["decision"] = ["Choose Approve or Reject."]
            });
        }

        var approved = string.Equals(request.Decision, "Approve", StringComparison.OrdinalIgnoreCase);
        if (!approved && string.IsNullOrWhiteSpace(request.Comments))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["comments"] = ["Provide a reason when rejecting a submission."]
            });
        }

        if (request.Comments?.Length > 4000)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["comments"] = ["The rejection reason must be 4,000 characters or fewer."]
            });
        }

        var submission = await db.Set<EnergySubmission>()
            .SingleOrDefaultAsync(
                x => x.Id == submissionId && x.OrganisationId == organisationId,
                cancellationToken);

        if (submission is null)
            return Results.NotFound();

        if (submission.Status != SubmissionStatus.RecommendedForApproval ||
            submission.SubmittedByUserId == approverId ||
            submission.ReviewedByUserId == approverId)
        {
            return Results.Conflict(new { message = "This submission is not eligible for your approval." });
        }

        var now = DateTimeOffset.UtcNow;
        if (approved)
            submission.Approve(approverId, now);
        else
            submission.Reject(approverId, now);

        db.Set<AuditEvent>().Add(new AuditEvent(
            approverId.ToString(),
            approved ? "SubmissionApproved" : "SubmissionRejected",
            nameof(EnergySubmission),
            submission.Id,
            now,
            correlationId: context.TraceIdentifier,
            afterState: approved ? "Approved" : request.Comments!.Trim()));

        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { submission.Id, status = submission.Status.ToString() });
    }

    private static async Task<IResult> GetReferenceDataAsync(
        DbContext db,
        CancellationToken cancellationToken)
    {
        var reportingPeriods = await db.Set<ReportingPeriod>()
            .Where(x => x.IsOpen)
            .OrderByDescending(x => x.Year)
            .Select(x => new { x.Id, x.Year, x.StartDate, x.EndDate })
            .ToListAsync(cancellationToken);

        var commodities = await db.Set<EnergyCommodity>()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Code, x.Name, x.BaseUnit })
            .ToListAsync(cancellationToken);

        return Results.Ok(new { reportingPeriods, commodities });
    }

    private static async Task<IResult> GetAdminOverviewAsync(
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out _, out var organisationId))
            return Results.Unauthorized();

        var submissions = db.Set<EnergySubmission>()
            .Where(x => x.OrganisationId == organisationId);

        var summary = new
        {
            totalSubmissions = await submissions.CountAsync(cancellationToken),
            drafts = await submissions.CountAsync(x => x.Status == SubmissionStatus.Draft, cancellationToken),
            awaitingReview = await submissions.CountAsync(
                x => x.Status == SubmissionStatus.Submitted || x.Status == SubmissionStatus.Resubmitted,
                cancellationToken),
            underReview = await submissions.CountAsync(
                x => x.Status == SubmissionStatus.UnderReview,
                cancellationToken),
            awaitingApproval = await submissions.CountAsync(
                x => x.Status == SubmissionStatus.RecommendedForApproval,
                cancellationToken),
            approved = await submissions.CountAsync(
                x => x.Status == SubmissionStatus.Approved,
                cancellationToken),
            rejected = await submissions.CountAsync(
                x => x.Status == SubmissionStatus.Rejected,
                cancellationToken),
            activeUsers = await db.Set<OrganisationUserAssignment>()
                .CountAsync(x => x.OrganisationId == organisationId && x.IsActive, cancellationToken)
        };

        return Results.Ok(summary);
    }

    private static bool TryGetScope(
        ClaimsPrincipal principal,
        out Guid userId,
        out Guid organisationId)
    {
        var hasUser = Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out userId);
        var hasOrganisation = Guid.TryParse(
            principal.FindFirstValue("organisation_id"),
            out organisationId);

        return hasUser && hasOrganisation;
    }
}

public sealed record CreateSubmissionRequest(
    Guid ReportingPeriodId,
    IReadOnlyList<EnergyRecordInput>? Records);

public sealed record EnergyRecordInput(
    Guid CommodityId,
    string FlowType,
    decimal Quantity,
    string Unit);

public sealed record ReviewRequest(string Decision, string Comments);

public sealed record ApprovalRequest(string Decision, string? Comments = null);

public sealed record EnergyRecordDetails(
    Guid CommodityId,
    string Commodity,
    string FlowType,
    decimal Quantity,
    string Unit,
    decimal EnergyTerajoules,
    bool UsedIllustrativeFactor);

public sealed record SubmissionListItem(
    Guid Id,
    Guid ReportingPeriodId,
    string Reference,
    string Status,
    int ReportingYear,
    DateTimeOffset? SubmittedAtUtc,
    int RecordCount);

public sealed record ProviderSubmissionListItem(
    Guid Id,
    Guid ReportingPeriodId,
    string Reference,
    string Status,
    int ReportingYear,
    DateTimeOffset? SubmittedAtUtc,
    int RecordCount,
    string? DecisionReason);
