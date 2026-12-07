using CED.Api.Security;
using CED.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CED.Api.Tests;

public sealed class CedApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string DemoPassword = "Integration-test-password-2026!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Issuer", "CED-Gate03");
        builder.UseSetting("Jwt:Audience", "CED-Gate03.Client");
        builder.UseSetting("Jwt:SigningKey", new string('k', 64));
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Data Source=ced-integration-tests.db");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "CED-Gate03",
                ["Jwt:Audience"] = "CED-Gate03.Client",
                ["Jwt:SigningKey"] = new string('k', 64),
                ["ConnectionStrings:DefaultConnection"] = "Data Source=ced-integration-tests.db"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContext>();
            services.RemoveAll<CEDDbContext>();
            services.RemoveAll<DbContextOptions<CEDDbContext>>();

            services.AddSingleton<SqliteConnection>(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                connection.Open();
                return connection;
            });

            services.AddDbContext<CEDDbContext>((serviceProvider, options) =>
                options.UseSqlite(serviceProvider.GetRequiredService<SqliteConnection>()));

            services.AddScoped<DbContext>(serviceProvider =>
                serviceProvider.GetRequiredService<CEDDbContext>());
        });
    }

    public async Task InitializeAsync()
    {
        using var client = CreateClient();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DbContext>();

        await db.Database.MigrateAsync();
        await CEDataSeeder.SeedAsync(db, PasswordHasher.Hash(DemoPassword));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
    }
}
