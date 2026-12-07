using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CED.Api.Endpoints;
using Xunit;

namespace CED.Api.Tests;

public sealed class CorrectionCycleTests(CedApiFactory factory) : IClassFixture<CedApiFactory>
{
    [Fact]
    public async Task ProviderCanCorrectAndResubmitBeforeIndependentApproval()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");

        var reference = await provider.GetFromJsonAsync<ReferenceDataResponse>("/api/reference-data");
        Assert.NotNull(reference);
        var period = Assert.Single(reference.ReportingPeriods, x => x.Year == 2026);
        var commodity = Assert.Single(reference.Commodities, x => x.Code == "ELECTRICITY");

        var created = await provider.PostAsJsonAsync("/api/submissions/",
            new CreateSubmissionRequest(period.Id,
                [new EnergyRecordInput(commodity.Id, "FinalConsumption", 4.5m, commodity.BaseUnit)]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var mine = await provider.GetFromJsonAsync<List<ProviderSubmissionListItem>>("/api/submissions/mine");
        var draft = Assert.Single(mine!, x => x.Status == "Draft");
        Assert.Equal(HttpStatusCode.OK,
            (await provider.PostAsJsonAsync($"/api/submissions/{draft.Id}/submit", new { })).StatusCode);

        using var reviewer = factory.CreateClient();
        await SignInAsync(reviewer, "reviewer@ced.demo");
        Assert.Equal(HttpStatusCode.OK,
            (await reviewer.PostAsJsonAsync($"/api/reviews/{draft.Id}/start", new { })).StatusCode);
        var correction = await reviewer.PostAsJsonAsync(
            $"/api/reviews/{draft.Id}/decision",
            new ReviewRequest("RequestCorrection", "Please reconcile the reported quantity with the source meter record."));
        Assert.Equal(HttpStatusCode.OK, correction.StatusCode);

        var update = await provider.PutAsJsonAsync($"/api/submissions/{draft.Id}/records",
            new CreateSubmissionRequest(period.Id,
                [new EnergyRecordInput(commodity.Id, "FinalConsumption", 9.75m, commodity.BaseUnit)]));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var correctedRecords = await provider.GetFromJsonAsync<List<EnergyRecordDetails>>(
            $"/api/submissions/{draft.Id}/records");
        Assert.Equal(9.75m, Assert.Single(correctedRecords!).Quantity);

        var resubmit = await provider.PostAsJsonAsync($"/api/submissions/{draft.Id}/submit", new { });
        Assert.Equal(HttpStatusCode.OK, resubmit.StatusCode);

        var reviewerQueue = await reviewer.GetFromJsonAsync<List<SubmissionListItem>>("/api/reviews/queue");
        Assert.Contains(reviewerQueue!, x => x.Id == draft.Id && x.Status == "Resubmitted");
        Assert.Equal(HttpStatusCode.OK,
            (await reviewer.PostAsJsonAsync($"/api/reviews/{draft.Id}/start", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await reviewer.PostAsJsonAsync(
                $"/api/reviews/{draft.Id}/decision",
                new ReviewRequest("RecommendApproval", "Corrected energy quantity reviewed."))).StatusCode);

        using var approver = factory.CreateClient();
        await SignInAsync(approver, "approver@ced.demo");
        var approval = await approver.PostAsJsonAsync(
            $"/api/approvals/{draft.Id}/decision", new ApprovalRequest("Approve"));
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);

        var finalHistory = await provider.GetFromJsonAsync<List<ProviderSubmissionListItem>>("/api/submissions/mine");
        Assert.Equal("Approved", Assert.Single(finalHistory!, x => x.Id == draft.Id).Status);
    }

    private static async Task SignInAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(email, CedApiFactory.DemoPassword));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    private sealed record ReferenceDataResponse(List<ReportingPeriodDto> ReportingPeriods, List<CommodityDto> Commodities);
    private sealed record ReportingPeriodDto(Guid Id, int Year);
    private sealed record CommodityDto(Guid Id, string Code, string Name, string BaseUnit);
}
