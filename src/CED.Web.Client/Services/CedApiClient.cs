using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace CED.Web.Client.Services;

public sealed class CedApiClient(HttpClient httpClient)
{
    private string? _accessToken;

    public string? DisplayName { get; private set; }
    public string? Email { get; private set; }
    public string? Role { get; private set; }
    public string? OrganisationCode { get; private set; }
    public string? OrganisationName { get; private set; }
    public Guid UserId { get; private set; }
    public Guid OrganisationId { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(_accessToken) && ExpiresAtUtc > DateTimeOffset.UtcNow;

    public event Action? AuthenticationChanged;
    public event Action? SessionExpired;

    public async Task<ApiResult<bool>> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "api/auth/login",
                new { Email = email, Password = password },
                cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return ApiResult<bool>.Fail("Email or password is incorrect.");

            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                return ApiResult<bool>.Fail("Your account does not have active organisation access.");

            if (!response.IsSuccessStatusCode)
                return ApiResult<bool>.Fail(GetFriendlyMessage(response.StatusCode));

            var login = await response.Content.ReadFromJsonAsync<LoginResponseDto>(
                cancellationToken: cancellationToken);

            if (login is null || string.IsNullOrWhiteSpace(login.AccessToken))
                return ApiResult<bool>.Fail("The sign-in response was incomplete. Please try again.");

            _accessToken = login.AccessToken;
            DisplayName = login.DisplayName;
            Email = login.Email;
            Role = login.Role;
            OrganisationCode = login.OrganisationCode;
            OrganisationName = login.OrganisationName;
            UserId = login.UserId;
            OrganisationId = login.OrganisationId;
            ExpiresAtUtc = login.ExpiresAtUtc;
            httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _accessToken);

            AuthenticationChanged?.Invoke();
            return ApiResult<bool>.Ok(true, "Signed in successfully.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<bool>.Fail("The CED service is unavailable. Please try again shortly.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiResult<bool>.Fail("The CED service took too long to respond. Please try again.");
        }
    }

    public void ExpireSession()
    {
        Logout();
        SessionExpired?.Invoke();
    }

    public void Logout()
    {
        _accessToken = null;
        DisplayName = null;
        Email = null;
        Role = null;
        OrganisationCode = null;
        OrganisationName = null;
        UserId = Guid.Empty;
        OrganisationId = Guid.Empty;
        ExpiresAtUtc = default;
        httpClient.DefaultRequestHeaders.Authorization = null;
        AuthenticationChanged?.Invoke();
    }

    public LoginResponseDto? GetSessionSnapshot() => IsAuthenticated
        ? new LoginResponseDto(
            _accessToken!, ExpiresAtUtc, UserId, Email!, DisplayName!, Role!,
            OrganisationId, OrganisationCode!, OrganisationName!)
        : null;

    public void RestoreSession(LoginResponseDto session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.ExpiresAtUtc <= DateTimeOffset.UtcNow || string.IsNullOrWhiteSpace(session.AccessToken))
        {
            Logout();
            return;
        }

        _accessToken = session.AccessToken;
        ExpiresAtUtc = session.ExpiresAtUtc;
        UserId = session.UserId;
        Email = session.Email;
        DisplayName = session.DisplayName;
        Role = session.Role;
        OrganisationId = session.OrganisationId;
        OrganisationCode = session.OrganisationCode;
        OrganisationName = session.OrganisationName;
        httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _accessToken);
        AuthenticationChanged?.Invoke();
    }

    public async Task<ApiResult<T>> GetAsync<T>(
        string path,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    ExpireSession();

                return ApiResult<T>.Fail(GetFriendlyMessage(response.StatusCode));
            }

            var data = await response.Content.ReadFromJsonAsync<T>(
                cancellationToken: cancellationToken);

            return data is null
                ? ApiResult<T>.Fail("The service returned no data.")
                : ApiResult<T>.Ok(data, "Loaded successfully.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail("The CED service is unavailable. Please try again shortly.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiResult<T>.Fail("The CED service took too long to respond. Please try again.");
        }
    }

    public async Task<ApiResult<bool>> PutAsync<TRequest>(
        string path,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PutAsJsonAsync(path, request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    ExpireSession();

                return ApiResult<bool>.Fail(GetFriendlyMessage(response.StatusCode));
            }

            return ApiResult<bool>.Ok(true, "Your corrections have been saved.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<bool>.Fail("The CED service is unavailable. Please try again shortly.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiResult<bool>.Fail("The CED service took too long to respond. Please try again.");
        }
    }

    public async Task<ApiResult<bool>> PostAsync<TRequest>(
        string path,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(path, request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    ExpireSession();

                return ApiResult<bool>.Fail(GetFriendlyMessage(response.StatusCode));
            }

            return ApiResult<bool>.Ok(true, "Your changes have been saved.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<bool>.Fail("The CED service is unavailable. Please try again shortly.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ApiResult<bool>.Fail("The CED service took too long to respond. Please try again.");
        }
    }

    private static string GetFriendlyMessage(System.Net.HttpStatusCode statusCode) =>
        statusCode switch
        {
            System.Net.HttpStatusCode.BadRequest =>
                "Some information needs attention. Check the fields and try again.",
            System.Net.HttpStatusCode.Forbidden =>
                "You do not have permission to complete this action.",
            System.Net.HttpStatusCode.NotFound =>
                "This item is no longer available. Refresh the page and try again.",
            System.Net.HttpStatusCode.Conflict =>
                "This item has changed or is not in the expected status. Refresh and try again.",
            (System.Net.HttpStatusCode)429 =>
                "Too many attempts were made. Please wait before trying again.",
            _ => "We could not complete that request. Please try again."
        };
}

public sealed record ApiResult<T>(bool Success, T? Data, string Message)
{
    public static ApiResult<T> Ok(T data, string message) => new(true, data, message);
    public static ApiResult<T> Fail(string message) => new(false, default, message);
}

public sealed record LoginResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    Guid UserId,
    string Email,
    string DisplayName,
    string Role,
    Guid OrganisationId,
    string OrganisationCode,
    string OrganisationName);

public sealed record SubmissionListItemDto(
    Guid Id,
    Guid ReportingPeriodId,
    string Reference,
    string Status,
    int ReportingYear,
    DateTimeOffset? SubmittedAtUtc,
    int RecordCount,
    string? DecisionReason = null);

public sealed record CreateSubmissionRequestDto(
    Guid ReportingPeriodId,
    IReadOnlyList<EnergyRecordInputDto> Records);

public sealed record EnergyRecordInputDto(
    Guid CommodityId,
    string FlowType,
    decimal Quantity,
    string Unit);

public sealed record ReviewRequestDto(string Decision, string Comments);

public sealed record ApprovalRequestDto(string Decision, string? Comments = null);

public sealed record ReferenceDataDto(
    IReadOnlyList<ReportingPeriodOptionDto> ReportingPeriods,
    IReadOnlyList<CommodityOptionDto> Commodities);

public sealed record ReportingPeriodOptionDto(
    Guid Id,
    int Year,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record CommodityOptionDto(
    Guid Id,
    string Code,
    string Name,
    string BaseUnit);

public sealed record AdminOverviewDto(
    int TotalSubmissions,
    int Drafts,
    int AwaitingReview,
    int UnderReview,
    int AwaitingApproval,
    int Approved,
    int Rejected,
    int ActiveUsers);

public sealed record EnergyRecordDetailsDto(
    Guid CommodityId,
    string Commodity,
    string FlowType,
    decimal Quantity,
    string Unit,
    decimal EnergyTerajoules,
    bool UsedIllustrativeFactor);
