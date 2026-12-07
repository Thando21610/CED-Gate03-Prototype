using CED.Api.Security;
using CED.Infrastructure;
using CED.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    var demoPassword = builder.Configuration["CED_DEMO_PASSWORD"];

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

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "CED.API",
    database = "SQLite"
}))
.WithName("HealthCheck");

app.Run();
