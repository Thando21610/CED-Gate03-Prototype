using System.Net;
using System.Net.Http.Json;
using CED.Api.Endpoints;
using Xunit;

namespace CED.Api.Tests;

public sealed class ProviderDraftTests(CedApiFactory factory) : IClassFixture<CedApiFactory>
{
    [Fact]
    public async Task ProviderCanEditSavedDraftBeforeSubmitting()
    {
        using var provider = factory.CreateClient();
        var login = await provider.PostAsJsonAsync("/api/auth/login", new
        {
            Email = "provider@ced.demo",
            Password = CedApiFactory.DemoPassword
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(token);
        provider.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.AccessToken);

        var reference = await provider.GetFromJsonAsync<ReferenceDataResponse>("/api/reference-data");
        Assert.NotNull(reference);
        var period = Assert.Single(reference.ReportingPeriods, x => x.Year == 2026);
        var commodity = Assert.Single(reference.Commodities, x => x.Code == "ELECTRICITY");

        var create = await provider.PostAsJsonAsync("/api/submissions/", new CreateSubmissionRequest(
            period.Id,
            [new EnergyRecordInput(commodity.Id, "FinalConsumption", 3.5m, commodity.BaseUnit)]));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        var list = await provider.GetFromJsonAsync<List<ProviderSubmissionListItem>>("/api/submissions/mine");
        var draft = Assert.Single(list!, x => x.Status == "Draft");

        var update = await provider.PutAsJsonAsync($"/api/submissions/{draft.Id}/records",
            new CreateSubmissionRequest(period.Id,
            [new EnergyRecordInput(commodity.Id, "FinalConsumption", 8.25m, commodity.BaseUnit)]));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var records = await provider.GetFromJsonAsync<List<EnergyRecordDetails>>(
            $"/api/submissions/{draft.Id}/records");
        var record = Assert.Single(records!);
        Assert.Equal(8.25m, record.Quantity);

        var submit = await provider.PostAsJsonAsync($"/api/submissions/{draft.Id}/submit", new { });
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
    }

    private sealed record ReferenceDataResponse(List<ReportingPeriodDto> ReportingPeriods, List<CommodityDto> Commodities);
    private sealed record ReportingPeriodDto(Guid Id, int Year);
    private sealed record CommodityDto(Guid Id, string Code, string Name, string BaseUnit);
}
