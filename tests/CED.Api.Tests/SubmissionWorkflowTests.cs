using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CED.Api.Endpoints;
using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CED.Api.Tests;

public sealed class SubmissionWorkflowTests(CedApiFactory factory)
    : IClassFixture<CedApiFactory>
{
    [Fact]
    public async Task ProviderReviewerAndApproverCanCompleteAnIndependentWorkflow()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");

        var referenceData = await provider.GetFromJsonAsync<ReferenceDataResponse>("/api/reference-data");
        Assert.NotNull(referenceData);

        var period = Assert.Single(referenceData.ReportingPeriods, x => x.Year == 2026);
        var commodity = Assert.Single(referenceData.Commodities, x => x.Code == "ELECTRICITY");

        var createResponse = await provider.PostAsJsonAsync(
            "/api/submissions/",
            new CreateSubmissionRequest(
                period.Id,
                [
                    new EnergyRecordInput(
                        commodity.Id,
                        "FinalConsumption",
                        12.5m,
                        commodity.BaseUnit)
                ]));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        using var providerQueueResponse = await provider.GetAsync("/api/submissions/mine");
        var providerQueueBody = await providerQueueResponse.Content.ReadAsStringAsync();
        Assert.True(providerQueueResponse.IsSuccessStatusCode, providerQueueBody);
        var providerQueue = JsonSerializer.Deserialize<List<SubmissionListItem>>(
            providerQueueBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var submission = Assert.Single(providerQueue!, x => x.Status == "Draft");
        Assert.Equal("Draft", submission.Status);

        var providerCannotReview = await provider.GetAsync("/api/reviews/queue");
        Assert.Equal(HttpStatusCode.Forbidden, providerCannotReview.StatusCode);

        var submitResponse = await provider.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/submit",
            new { });
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);

        using var reviewer = factory.CreateClient();
        await SignInAsync(reviewer, "reviewer@ced.demo");

        var reviewQueue = await reviewer.GetFromJsonAsync<List<SubmissionListItem>>("/api/reviews/queue");
        Assert.Contains(reviewQueue!, x => x.Id == submission.Id && x.Status == "Submitted");

        var startReview = await reviewer.PostAsJsonAsync(
            $"/api/reviews/{submission.Id}/start",
            new { });
        Assert.Equal(HttpStatusCode.OK, startReview.StatusCode);

        var reviewDecision = await reviewer.PostAsJsonAsync(
            $"/api/reviews/{submission.Id}/decision",
            new ReviewRequest("RecommendApproval", "Energy records checked for the POC workflow."));
        Assert.Equal(HttpStatusCode.OK, reviewDecision.StatusCode);

        using var approver = factory.CreateClient();
        await SignInAsync(approver, "approver@ced.demo");

        var approvalQueue = await approver.GetFromJsonAsync<List<SubmissionListItem>>("/api/approvals/queue");
        Assert.Contains(approvalQueue!, x =>
            x.Id == submission.Id && x.Status == "RecommendedForApproval");

        var approvalDecision = await approver.PostAsJsonAsync(
            $"/api/approvals/{submission.Id}/decision",
            new ApprovalRequest("Approve"));
        Assert.Equal(HttpStatusCode.OK, approvalDecision.StatusCode);

        var finalProviderQueue = await provider.GetFromJsonAsync<List<SubmissionListItem>>("/api/submissions/mine");
        Assert.Contains(finalProviderQueue!, x => x.Id == submission.Id && x.Status == "Approved");
    }

    [Fact]
    public async Task RolePoliciesRestrictCrossWorkspaceApiAccess()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");
        Assert.Equal(HttpStatusCode.OK, (await provider.GetAsync("/api/submissions/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await provider.GetAsync("/api/reviews/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await provider.GetAsync("/api/approvals/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await provider.GetAsync("/api/admin/overview")).StatusCode);

        using var reviewer = factory.CreateClient();
        await SignInAsync(reviewer, "reviewer@ced.demo");
        Assert.Equal(HttpStatusCode.OK, (await reviewer.GetAsync("/api/reviews/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync("/api/submissions/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync("/api/approvals/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync("/api/admin/overview")).StatusCode);

        using var approver = factory.CreateClient();
        await SignInAsync(approver, "approver@ced.demo");
        Assert.Equal(HttpStatusCode.OK, (await approver.GetAsync("/api/approvals/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync("/api/submissions/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync("/api/reviews/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync("/api/admin/overview")).StatusCode);

        using var administrator = factory.CreateClient();
        await SignInAsync(administrator, "admin@ced.demo");
        Assert.Equal(HttpStatusCode.OK, (await administrator.GetAsync("/api/admin/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await administrator.GetAsync("/api/reviews/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await administrator.GetAsync("/api/submissions/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await administrator.GetAsync("/api/approvals/queue")).StatusCode);
    }

    [Fact]
    public async Task ApproverMustProvideAReasonWhenRejecting()
    {
        using var approver = factory.CreateClient();
        await SignInAsync(approver, "approver@ced.demo");

        var response = await approver.PostAsJsonAsync(
            $"/api/approvals/{Guid.NewGuid()}/decision",
            new ApprovalRequest("Reject"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReadinessEndpointVerifiesDatabaseConnectivity()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ApproverRejectsWithReasonAndReasonIsAudited()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");
        var referenceData = await provider.GetFromJsonAsync<ReferenceDataResponse>("/api/reference-data");
        Assert.NotNull(referenceData);
        var period = Assert.Single(referenceData.ReportingPeriods, x => x.Year == 2026);
        var commodity = Assert.Single(referenceData.Commodities, x => x.Code == "ELECTRICITY");

        var createResponse = await provider.PostAsJsonAsync(
            "/api/submissions/",
            new CreateSubmissionRequest(period.Id,
            [new EnergyRecordInput(commodity.Id, "FinalConsumption", 7.5m, commodity.BaseUnit)]));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var providerItems = await provider.GetFromJsonAsync<List<ProviderSubmissionListItem>>("/api/submissions/mine");
        var submission = Assert.Single(providerItems!, x => x.Status == "Draft");
        Assert.Equal(HttpStatusCode.OK, (await provider.PostAsJsonAsync($"/api/submissions/{submission.Id}/submit", new { })).StatusCode);

        using var reviewer = factory.CreateClient();
        await SignInAsync(reviewer, "reviewer@ced.demo");
        Assert.Equal(HttpStatusCode.OK, (await reviewer.PostAsJsonAsync($"/api/reviews/{submission.Id}/start", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reviewer.PostAsJsonAsync(
            $"/api/reviews/{submission.Id}/decision",
            new ReviewRequest("RecommendApproval", "Reviewed for rejection-path regression."))).StatusCode);

        using var approver = factory.CreateClient();
        await SignInAsync(approver, "approver@ced.demo");
        var missingReason = await approver.PostAsJsonAsync(
            $"/api/approvals/{submission.Id}/decision", new ApprovalRequest("Reject"));
        Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);

        const string reason = "The submitted energy values do not reconcile with the supporting source records.";
        var rejection = await approver.PostAsJsonAsync(
            $"/api/approvals/{submission.Id}/decision", new ApprovalRequest("Reject", reason));
        Assert.Equal(HttpStatusCode.OK, rejection.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DbContext>();
        var audit = await db.Set<AuditEvent>().SingleAsync(x =>
            x.EntityId == submission.Id && x.EventType == "SubmissionRejected");
        Assert.Contains(reason, audit.AfterState);

        var providerHistory = await provider.GetFromJsonAsync<List<ProviderSubmissionListItem>>("/api/submissions/mine");
        var rejectedItem = Assert.Single(providerHistory!, x => x.Id == submission.Id);
        Assert.Equal(reason, rejectedItem.DecisionReason);
    }

    [Fact]
    public async Task InvalidCredentialsAreRejected()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("provider@ced.demo", "incorrect-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProviderCannotCreateSubmissionWithZeroQuantity()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");

        var referenceData = await provider.GetFromJsonAsync<ReferenceDataResponse>("/api/reference-data");
        Assert.NotNull(referenceData);

        var period = Assert.Single(referenceData.ReportingPeriods, x => x.Year == 2026);
        var commodity = Assert.Single(referenceData.Commodities, x => x.Code == "ELECTRICITY");

        var response = await provider.PostAsJsonAsync(
            "/api/submissions/",
            new CreateSubmissionRequest(
                period.Id,
                [
                    new EnergyRecordInput(
                        commodity.Id,
                        "FinalConsumption",
                        0m,
                        commodity.BaseUnit)
                ]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task SignInAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(email, CedApiFactory.DemoPassword));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    private sealed record ReferenceDataResponse(
        List<ReportingPeriodDto> ReportingPeriods,
        List<CommodityDto> Commodities);

    private sealed record ReportingPeriodDto(Guid Id, int Year);

    private sealed record CommodityDto(Guid Id, string Code, string Name, string BaseUnit);
}
