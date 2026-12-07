using CED.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CED.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=ced-gate03.db";

        services.AddDbContext<CEDDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<DbContext>(sp =>
            sp.GetRequiredService<CEDDbContext>());

        return services;
    }
}
