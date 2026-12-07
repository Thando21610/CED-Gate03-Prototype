using System.Net;
using System.Net.Http.Json;
using CED.Api.Endpoints;
using CED.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CED.Api.Tests;

public sealed class AdminManagementTests(CedApiFactory factory) : IClassFixture<CedApiFactory>
{
    [Fact]
    public async Task AdministratorCanCreateChangeAndDeactivateOrganisationUser()
    {
        using var admin = factory.CreateClient();
        await SignInAsync(admin, "admin@ced.demo");

        var email = $"ced.user.{Guid.NewGuid():N}@example.test";
        var create = await admin.PostAsJsonAsync("/api/admin/users", new
        {
            Email = email,
            DisplayName = "CED Test User",
            Role = "Provider",
            Password = "A-strong-demo-password-2026"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<AdminUserItem>();
        Assert.NotNull(created);
        Assert.Equal(email, created.Email);
        Assert.Equal("Provider", created.Role);
        Assert.True(created.IsActive);

        using var newUser = factory.CreateClient();
        var newUserLogin = await newUser.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = "A-strong-demo-password-2026"
        });
        Assert.Equal(HttpStatusCode.OK, newUserLogin.StatusCode);
        var newUserToken = await newUserLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(newUserToken);
        newUser.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", newUserToken.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await newUser.GetAsync("/api/auth/me")).StatusCode);

        var list = await admin.GetFromJsonAsync<List<AdminUserItem>>("/api/admin/users");
        Assert.Contains(list!, x => x.Id == created.Id);

        var changeRole = await admin.PutAsJsonAsync($"/api/admin/users/{created.Id}/role", new { Role = "Reviewer" });
        Assert.Equal(HttpStatusCode.OK, changeRole.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await newUser.GetAsync("/api/auth/me")).StatusCode);

        var deactivate = await admin.PutAsJsonAsync($"/api/admin/users/{created.Id}/status", new { IsActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        var inactiveList = await admin.GetFromJsonAsync<List<AdminUserItem>>("/api/admin/users");
        var inactive = Assert.Single(inactiveList!, x => x.Id == created.Id);
        Assert.Equal("Reviewer", inactive.Role);
        Assert.False(inactive.IsActive);

        var activate = await admin.PutAsJsonAsync($"/api/admin/users/{created.Id}/status", new { IsActive = true });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await newUser.GetAsync("/api/auth/me")).StatusCode);
        var activeList = await admin.GetFromJsonAsync<List<AdminUserItem>>("/api/admin/users");
        var active = Assert.Single(activeList!, x => x.Id == created.Id);
        Assert.True(active.IsActive);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DbContext>();
        Assert.Contains(await db.Set<AuditEvent>().Where(x => x.EntityId != Guid.Empty).ToListAsync(),
            x => x.EventType == "OrganisationUserCreated" && x.AfterState!.Contains(email));
        Assert.Contains(await db.Set<AuditEvent>().ToListAsync(), x => x.EventType == "OrganisationUserRoleChanged");
        Assert.Contains(await db.Set<AuditEvent>().ToListAsync(), x => x.EventType == "OrganisationUserDeactivated");
        Assert.Contains(await db.Set<AuditEvent>().ToListAsync(), x => x.EventType == "OrganisationUserActivated");
    }

    [Fact]
    public async Task AdministratorCannotDeactivateOrDemoteTheLastAdministrator()
    {
        using var admin = factory.CreateClient();
        await SignInAsync(admin, "admin@ced.demo");

        var selfDeactivate = await admin.PutAsJsonAsync(
            $"/api/admin/users/{await GetCurrentUserIdAsync(admin)}/status",
            new { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, selfDeactivate.StatusCode);

        var selfRoleChange = await admin.PutAsJsonAsync(
            $"/api/admin/users/{await GetCurrentUserIdAsync(admin)}/role",
            new { Role = "Provider" });
        Assert.Equal(HttpStatusCode.Conflict, selfRoleChange.StatusCode);

        var users = await admin.GetFromJsonAsync<List<AdminUserItem>>("/api/admin/users");
        var adminUser = Assert.Single(users!, x => x.Role == "Administrator" && x.IsActive);
        var demoteOtherLastAdmin = await admin.PutAsJsonAsync(
            $"/api/admin/users/{adminUser.Id}/role", new { Role = "Approver" });
        Assert.Equal(HttpStatusCode.Conflict, demoteOtherLastAdmin.StatusCode);
    }

    [Fact]
    public async Task NonAdministratorCannotManageUsers()
    {
        using var provider = factory.CreateClient();
        await SignInAsync(provider, "provider@ced.demo");

        Assert.Equal(HttpStatusCode.Forbidden, (await provider.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await provider.PostAsJsonAsync("/api/admin/users", new
        {
            Email = "not-allowed@example.test",
            DisplayName = "Not Allowed",
            Role = "Provider",
            Password = "A-strong-demo-password-2026"
        })).StatusCode);
    }

    [Fact]
    public async Task AdministratorCreationValidatesFieldsAndRejectsDuplicateEmails()
    {
        using var admin = factory.CreateClient();
        await SignInAsync(admin, "admin@ced.demo");

        var invalid = await admin.PostAsJsonAsync("/api/admin/users", new
        {
            Email = "bad-email",
            DisplayName = "",
            Role = "SuperUser",
            Password = "short"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var duplicate = await admin.PostAsJsonAsync("/api/admin/users", new
        {
            Email = "provider@ced.demo",
            DisplayName = "Duplicate Provider",
            Role = "Provider",
            Password = "A-strong-demo-password-2026"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    private static async Task SignInAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = CedApiFactory.DemoPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    private static async Task<Guid> GetCurrentUserIdAsync(HttpClient client)
    {
        var me = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        Assert.NotNull(me);
        return Guid.Parse(me.UserId);
    }

    private sealed record CurrentUserResponse(string UserId);
}
