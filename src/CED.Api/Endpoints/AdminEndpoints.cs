using System.Security.Claims;
using CED.Api.Security;
using CED.Domain.Entities;
using CED.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CED.Api.Endpoints;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/admin")
            .WithTags("Administration")
            .RequireAuthorization("AdministratorOnly");

        admin.MapGet("/users", GetUsersAsync);
        admin.MapPost("/users", CreateUserAsync);
        admin.MapPut("/users/{userId:guid}/role", ChangeRoleAsync);
        admin.MapPut("/users/{userId:guid}/status", ChangeStatusAsync);

        return endpoints;
    }

    private static async Task<IResult> GetUsersAsync(
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out _, out var organisationId))
            return Results.Unauthorized();

        var assignments = await db.Set<OrganisationUserAssignment>()
            .Where(x => x.OrganisationId == organisationId)
            .ToListAsync(cancellationToken);

        var userIds = assignments.Select(x => x.UserAccountId).Distinct().ToArray();
        var accounts = await db.Set<UserAccount>()
            .Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var users = assignments
            .Where(x => accounts.ContainsKey(x.UserAccountId))
            .Select(assignment =>
            {
                var user = accounts[assignment.UserAccountId];
                return new AdminUserItem(
                    user.Id,
                    user.Email,
                    user.DisplayName,
                    assignment.Role.ToString(),
                    assignment.IsActive,
                    user.CreatedAtUtc,
                    assignment.UpdatedAtUtc);
            })
            .OrderBy(x => x.DisplayName)
            .ToList();

        return Results.Ok(users);
    }

    private static async Task<IResult> CreateUserAsync(
        CreateAdminUserRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var actorId, out var organisationId))
            return Results.Unauthorized();

        var errors = new Dictionary<string, string[]>();
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) ||
            !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
            errors["email"] = ["Enter a valid email address (maximum 254 characters)."];

        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 150)
            errors["displayName"] = ["Enter a display name (maximum 150 characters)."];

        if (string.IsNullOrWhiteSpace(request.Password) ||
            request.Password.Length < 12 || request.Password.Length > 128)
            errors["password"] = ["Use a password between 12 and 128 characters."];

        if (!Enum.TryParse<UserRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
            errors["role"] = ["Choose Provider, Reviewer, Approver or Administrator."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        if (await db.Set<UserAccount>().AnyAsync(x => x.Email == email, cancellationToken))
            return Results.Conflict(new { message = "An account with this email already exists. Ask an administrator to review the existing account instead of creating a duplicate." });

        var organisation = await db.Set<Organisation>()
            .SingleOrDefaultAsync(x => x.Id == organisationId && x.IsActive, cancellationToken);
        if (organisation is null)
            return Results.Conflict(new { message = "Your organisation is not currently active." });

        var user = new UserAccount(email, displayName, role);
        user.SetPasswordHash(PasswordHasher.Hash(request.Password!));
        var assignment = new OrganisationUserAssignment(user.Id, organisationId, role);
        db.Set<UserAccount>().Add(user);
        db.Set<OrganisationUserAssignment>().Add(assignment);
        db.Set<AuditEvent>().Add(new AuditEvent(
            actorId.ToString(),
            "OrganisationUserCreated",
            nameof(OrganisationUserAssignment),
            assignment.Id,
            DateTimeOffset.UtcNow,
            organisation.Code,
            correlationId: context.TraceIdentifier,
            afterState: $"{email}|{role}"));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Created("/api/admin/users",
            new AdminUserItem(user.Id, user.Email, user.DisplayName, role.ToString(),
                assignment.IsActive, user.CreatedAtUtc, assignment.UpdatedAtUtc));
    }

    private static async Task<IResult> ChangeRoleAsync(
        Guid userId,
        ChangeUserRoleRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var actorId, out var organisationId))
            return Results.Unauthorized();

        if (userId == actorId)
            return Results.Conflict(new { message = "You cannot change your own administrator role." });

        if (!Enum.TryParse<UserRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["role"] = ["Choose a valid CED role."]
            });

        var assignment = await db.Set<OrganisationUserAssignment>()
            .SingleOrDefaultAsync(x => x.UserAccountId == userId &&
                                       x.OrganisationId == organisationId,
                cancellationToken);
        if (assignment is null)
            return Results.NotFound();

        var previousRole = assignment.Role;
        if (previousRole == UserRole.Administrator && role != UserRole.Administrator && assignment.IsActive)
        {
            var activeAdministrators = await db.Set<OrganisationUserAssignment>()
                .CountAsync(x => x.OrganisationId == organisationId &&
                                 x.Role == UserRole.Administrator && x.IsActive,
                    cancellationToken);
            if (activeAdministrators <= 1)
                return Results.Conflict(new { message = "The organisation must retain at least one active administrator." });
        }

        assignment.ChangeRole(role);
        db.Set<AuditEvent>().Add(new AuditEvent(
            actorId.ToString(),
            "OrganisationUserRoleChanged",
            nameof(OrganisationUserAssignment),
            assignment.Id,
            DateTimeOffset.UtcNow,
            correlationId: context.TraceIdentifier,
            beforeState: previousRole.ToString(),
            afterState: role.ToString()));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { userId, role = role.ToString(), assignment.IsActive });
    }

    private static async Task<IResult> ChangeStatusAsync(
        Guid userId,
        ChangeUserStatusRequest request,
        HttpContext context,
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryGetScope(context.User, out var actorId, out var organisationId))
            return Results.Unauthorized();

        if (userId == actorId && !request.IsActive)
            return Results.Conflict(new { message = "You cannot deactivate your own administrator access." });

        var assignment = await db.Set<OrganisationUserAssignment>()
            .SingleOrDefaultAsync(x => x.UserAccountId == userId &&
                                       x.OrganisationId == organisationId,
                cancellationToken);
        if (assignment is null)
            return Results.NotFound();

        if (assignment.IsActive == request.IsActive)
            return Results.Ok(new { userId, isActive = assignment.IsActive });

        if (!request.IsActive && assignment.Role == UserRole.Administrator)
        {
            var activeAdministrators = await db.Set<OrganisationUserAssignment>()
                .CountAsync(x => x.OrganisationId == organisationId &&
                                 x.Role == UserRole.Administrator && x.IsActive,
                    cancellationToken);
            if (activeAdministrators <= 1)
                return Results.Conflict(new { message = "The organisation must retain at least one active administrator." });
        }

        if (request.IsActive) assignment.Activate();
        else assignment.Deactivate();

        db.Set<AuditEvent>().Add(new AuditEvent(
            actorId.ToString(),
            request.IsActive ? "OrganisationUserActivated" : "OrganisationUserDeactivated",
            nameof(OrganisationUserAssignment),
            assignment.Id,
            DateTimeOffset.UtcNow,
            correlationId: context.TraceIdentifier,
            beforeState: request.IsActive ? "Inactive" : "Active",
            afterState: request.IsActive ? "Active" : "Inactive"));

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new { userId, isActive = assignment.IsActive });
    }

    private static bool TryGetScope(
        ClaimsPrincipal principal,
        out Guid userId,
        out Guid organisationId)
    {
        var hasUser = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
        var hasOrganisation = Guid.TryParse(principal.FindFirstValue("organisation_id"), out organisationId);
        return hasUser && hasOrganisation;
    }
}

public sealed record CreateAdminUserRequest(string? Email, string? DisplayName, string? Role, string? Password);
public sealed record ChangeUserRoleRequest(string Role);
public sealed record ChangeUserStatusRequest(bool IsActive);
public sealed record AdminUserItem(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
