using CED.Domain.Entities;
using CED.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CED.Infrastructure.Persistence;

public static class CEDataSeeder
{
    public static async Task SeedAsync(
        DbContext db,
        string demoPasswordHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(demoPasswordHash);

        if (!await db.Set<Organisation>().AnyAsync(cancellationToken))
        {
            db.Set<Organisation>().AddRange(
                new Organisation("DEMO-UTILITY", "Simulated Energy Utility"),
                new Organisation("DEMO-MUNICIPAL", "Simulated Municipality"));
        }

        if (!await db.Set<ReportingPeriod>().AnyAsync(cancellationToken))
        {
            var period2025 = new ReportingPeriod(
                2025,
                new DateOnly(2025, 1, 1),
                new DateOnly(2025, 12, 31));

            period2025.Close();

            db.Set<ReportingPeriod>().AddRange(
                period2025,
                new ReportingPeriod(
                    2026,
                    new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 12, 31)));
        }

        if (!await db.Set<EnergyCommodity>().AnyAsync(cancellationToken))
        {
            db.Set<EnergyCommodity>().AddRange(
                new EnergyCommodity("ELECTRICITY", "Electricity", "GWh"),
                new EnergyCommodity("COAL", "Coal", "kt"));
        }

        await db.SaveChangesAsync(cancellationToken);

        var demoUsers = new[]
        {
            (Email: "provider@ced.demo", Name: "Demo Data Provider", Role: UserRole.Provider),
            (Email: "reviewer@ced.demo", Name: "Demo Reviewer", Role: UserRole.Reviewer),
            (Email: "approver@ced.demo", Name: "Demo Approver", Role: UserRole.Approver),
            (Email: "admin@ced.demo", Name: "Demo Administrator", Role: UserRole.Administrator)
        };

        foreach (var demoUser in demoUsers)
        {
            var user = await db.Set<UserAccount>()
                .SingleOrDefaultAsync(
                    x => x.Email == demoUser.Email,
                    cancellationToken);

            if (user is null)
            {
                user = new UserAccount(
                    demoUser.Email,
                    demoUser.Name,
                    demoUser.Role);

                user.SetPasswordHash(demoPasswordHash);
                db.Set<UserAccount>().Add(user);
            }
            else
            {
                // Keep the isolated POC demo accounts aligned with the configured demo password.
                user.SetPasswordHash(demoPasswordHash);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var organisation = await db.Set<Organisation>()
            .SingleAsync(x => x.Code == "DEMO-UTILITY", cancellationToken);

        foreach (var demoUser in demoUsers)
        {
            var user = await db.Set<UserAccount>()
                .SingleAsync(
                    x => x.Email == demoUser.Email,
                    cancellationToken);

            var assignmentExists = await db.Set<OrganisationUserAssignment>()
                .AnyAsync(
                    x => x.UserAccountId == user.Id &&
                         x.OrganisationId == organisation.Id,
                    cancellationToken);

            if (!assignmentExists)
            {
                db.Set<OrganisationUserAssignment>().Add(
                    new OrganisationUserAssignment(
                        user.Id,
                        organisation.Id,
                        demoUser.Role));
            }
        }

        var electricity = await db.Set<EnergyCommodity>()
            .SingleAsync(x => x.Code == "ELECTRICITY", cancellationToken);

        var coal = await db.Set<EnergyCommodity>()
            .SingleAsync(x => x.Code == "COAL", cancellationToken);

        var effectiveFrom = new DateOnly(2000, 1, 1);
        const string source = "SIMULATED POC FACTOR - illustrative only";

        if (!await db.Set<ConversionFactor>().AnyAsync(
            x => x.CommodityId == electricity.Id &&
                 x.FromUnit == "GWh" &&
                 x.EffectiveFrom == effectiveFrom,
            cancellationToken))
        {
            db.Set<ConversionFactor>().Add(
                new ConversionFactor(
                    electricity.Id, "GWh", 3.6m, source, effectiveFrom));
        }

        if (!await db.Set<ConversionFactor>().AnyAsync(
            x => x.CommodityId == coal.Id &&
                 x.FromUnit == "kt" &&
                 x.EffectiveFrom == effectiveFrom,
            cancellationToken))
        {
            db.Set<ConversionFactor>().Add(
                new ConversionFactor(
                    coal.Id, "kt", 24m, source, effectiveFrom));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
