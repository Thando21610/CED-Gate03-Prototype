using System.Security.Claims;
using CED.Api.Security;
using CED.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CED.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Authentication");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting("login");

        group.MapGet("/me", (ClaimsPrincipal principal) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = principal.FindFirstValue(ClaimTypes.Email);
            var name = principal.FindFirstValue(ClaimTypes.Name);
            var role = principal.FindFirstValue(ClaimTypes.Role);
            var organisationId = principal.FindFirstValue("organisation_id");
            var organisationCode = principal.FindFirstValue("organisation_code");

            return Results.Ok(new
            {
                userId,
                email,
                displayName = name,
                role,
                organisationId,
                organisationCode
            });
        }).RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        HttpContext httpContext,
        DbContext db,
        JwtTokenService tokenService,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Email))
            errors["email"] = ["Enter your email address."];

        if (string.IsNullOrWhiteSpace(request.Password))
            errors["password"] = ["Enter your password."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var email = request.Email!.Trim().ToLowerInvariant();
        var user = await db.Set<UserAccount>()
            .SingleOrDefaultAsync(x => x.Email == email, cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !PasswordHasher.Verify(request.Password!, user.PasswordHash))
        {
            return Results.Unauthorized();
        }

        var memberships = db.Set<OrganisationUserAssignment>()
            .Where(x => x.UserAccountId == user.Id && x.IsActive)
            .Join(
                db.Set<Organisation>().Where(x => x.IsActive),
                assignment => assignment.OrganisationId,
                organisation => organisation.Id,
                (assignment, organisation) => new { Assignment = assignment, Organisation = organisation });

        if (!string.IsNullOrWhiteSpace(request.OrganisationCode))
        {
            var organisationCode = request.OrganisationCode.Trim().ToUpperInvariant();
            memberships = memberships.Where(x => x.Organisation.Code == organisationCode);
        }

        var membership = await memberships
            .OrderBy(x => x.Organisation.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (membership is null)
            return Results.Forbid();

        var (token, expiresAtUtc) = tokenService.CreateToken(
            user,
            membership.Assignment,
            membership.Organisation);

        db.Set<AuditEvent>().Add(new AuditEvent(
            user.Id.ToString(),
            "AuthenticationSucceeded",
            nameof(UserAccount),
            user.Id,
            DateTimeOffset.UtcNow,
            membership.Organisation.Code,
            correlationId: httpContext.TraceIdentifier));

        await db.SaveChangesAsync(cancellationToken);

        httpContext.Response.Headers["Cache-Control"] = "no-store";
        httpContext.Response.Headers["Pragma"] = "no-cache";

        return Results.Ok(new LoginResponse(
            token,
            expiresAtUtc,
            user.Id,
            user.Email,
            user.DisplayName,
            membership.Assignment.Role.ToString(),
            membership.Organisation.Id,
            membership.Organisation.Code,
            membership.Organisation.Name));
    }
}

public sealed record LoginRequest(
    string? Email,
    string? Password,
    string? OrganisationCode = null);

public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    Guid UserId,
    string Email,
    string DisplayName,
    string Role,
    Guid OrganisationId,
    string OrganisationCode,
    string OrganisationName);
