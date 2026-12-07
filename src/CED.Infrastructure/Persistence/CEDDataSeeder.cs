using CED.Domain.Entities;
using CED.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CED.Infrastructure.Persistence;

public static class CEDDataSeeder
{
    public static async Task SeedAsync(
        CEDDbContext db,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Organisations.AnyAsync(cancellationToken))
        {
            db.Organisations.AddRange(
                new Organisation("DEMO-UTILITY", "Simulated Energy Utility"),
                new Organisation("DEMO-MUNICIPAL", "Simulated Municipality"));
        }

        if (!await db.ReportingPeriods.AnyAsync(cancellationToken))
        {
            var period2025 = new ReportingPeriod(
                2025,
                new DateOnly(2025, 1, 1),
                new DateOnly(2025, 12, 31));

            period2025.Close();

            db.ReportingPeriods.AddRange(
                period2025,
                new ReportingPeriod(
                    2026,
                    new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 12, 31)));
        }

        if (!await db.UserAccounts.AnyAsync(cancellationToken))
        {
            db.UserAccounts.AddRange(
                new UserAccount(
                    "provider@ced.demo",
                    "Demo Data Provider",
                    UserRole.Provider),
                new UserAccount(
                    "reviewer@ced.demo",
                    "Demo Reviewer",
                    UserRole.Reviewer),
                new UserAccount(
                    "approver@ced.demo",
                    "Demo Approver",
                    UserRole.Approver),
                new UserAccount(
                    "admin@ced.demo",
                    "Demo Administrator",
                    UserRole.Administrator));
        }

        if (!await db.EnergyCommodities.AnyAsync(cancellationToken))
        {
            db.EnergyCommodities.AddRange(
                new EnergyCommodity("ELECTRICITY", "Electricity", "GWh"),
                new EnergyCommodity("COAL", "Coal", "kt"));
        }

        await db.SaveChangesAsync(cancellationToken);

        var electricity = await db.EnergyCommodities
            .SingleAsync(x => x.Code == "ELECTRICITY", cancellationToken);

        var coal = await db.EnergyCommodities
            .SingleAsync(x => x.Code == "COAL", cancellationToken);

        var effectiveFrom = new DateOnly(2000, 1, 1);
        const string source = "SIMULATED POC FACTOR - illustrative only";

        if (!await db.ConversionFactors.AnyAsync(
                x => x.CommodityId == electricity.Id
                     && x.FromUnit == "GWh"
                     && x.EffectiveFrom == effectiveFrom,
                cancellationToken))
        {
            db.ConversionFactors.Add(new ConversionFactor(
                electricity.Id,
                "GWh",
                3.6m,
                source,
                effectiveFrom));
        }

        if (!await db.ConversionFactors.AnyAsync(
                x => x.CommodityId == coal.Id
                     && x.FromUnit == "kt"
                     && x.EffectiveFrom == effectiveFrom,
                cancellationToken))
        {
            db.ConversionFactors.Add(new ConversionFactor(
                coal.Id,
                "kt",
                24m,
                source,
                effectiveFrom));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
