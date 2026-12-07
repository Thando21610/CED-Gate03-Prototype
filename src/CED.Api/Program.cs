using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using CED.Api.Endpoints;
using CED.Api.Security;
using CED.Domain.Enums;
using CED.Infrastructure;
using CED.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>() ?? new JwtOptions();

if (Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
{
    throw new InvalidOperationException(
        "Configure Jwt:SigningKey with a secret of at least 32 bytes using user-secrets or an environment variable.");
}

builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddScoped<JwtTokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ProviderOnly",
        policy => policy.RequireRole(UserRole.Provider.ToString()));
    options.AddPolicy("ReviewerOnly",
        policy => policy.RequireRole(UserRole.Reviewer.ToString()));
    options.AddPolicy("ApproverOnly",
        policy => policy.RequireRole(UserRole.Approver.ToString()));
    options.AddPolicy("AdministratorOnly",
        policy => policy.RequireRole(UserRole.Administrator.ToString()));
    options.AddPolicy("ReviewTeam",
        policy => policy.RequireRole(
            UserRole.Reviewer.ToString(),
            UserRole.Administrator.ToString()));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsEnvironment("Testing") ? 1000 : 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

// Respect the HTTPS scheme forwarded by the managed Railway/IIS reverse proxy.
app.UseForwardedHeaders();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CED.Api");

        if (exception is not null)
            logger.LogError(exception, "Unhandled API error. Trace ID: {TraceId}", context.TraceIdentifier);

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(new
        {
            title = "An unexpected error occurred.",
            status = StatusCodes.Status500InternalServerError,
            detail = "The request could not be completed. Please try again or contact support.",
            traceId = context.TraceIdentifier
        });
    });
});

var enableDemoSeeding = app.Environment.IsDevelopment() ||
    app.Environment.IsEnvironment("Testing") ||
    (app.Environment.IsStaging() && builder.Configuration.GetValue<bool>("CED_ENABLE_DEMO_SEEDING"));

if (enableDemoSeeding)
{
    var demoPassword = builder.Configuration["CED_DEMO_PASSWORD"];
    if (string.IsNullOrWhiteSpace(demoPassword) && app.Environment.IsEnvironment("Testing"))
        demoPassword = "Demo@2026";

    if (string.IsNullOrWhiteSpace(demoPassword))
    {
        throw new InvalidOperationException(
            "Set the CED_DEMO_PASSWORD environment variable before starting the API.");
    }

    var demoPasswordHash = PasswordHasher.Hash(demoPassword);

    await using var scope = app.Services.CreateAsyncScope();

    var db = scope.ServiceProvider.GetRequiredService<DbContext>();

    await db.Database.MigrateAsync();
    await CEDataSeeder.SeedAsync(db, demoPasswordHash);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "CED.API"
}))
.WithName("HealthCheck");

app.MapGet("/health/ready", async (DbContext db, CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? Results.Ok(new { status = "ready", database = "connected" })
            : Results.Problem("The database is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch
    {
        return Results.Problem("The database is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
})
.WithName("ReadinessCheck");

app.MapAuthEndpoints();
app.MapSubmissionEndpoints();
app.MapAdminEndpoints();

app.Run();

public partial class Program { }
