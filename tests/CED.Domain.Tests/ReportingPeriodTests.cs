using CED.Domain.Entities;

namespace CED.Domain.Tests;

public class ReportingPeriodTests
{
    [Fact]
    public void NewReportingPeriod_SetsDetailsAndDefaultsToOpen()
    {
        var period = new ReportingPeriod(
            2026,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31));

        Assert.Equal(2026, period.Year);
        Assert.Equal(new DateOnly(2026, 1, 1), period.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), period.EndDate);
        Assert.True(period.IsOpen);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void Constructor_RejectsYearOutsideSupportedRange(int year)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReportingPeriod(
                year,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 12, 31)));
    }

    [Theory]
    [InlineData(2000)]
    [InlineData(2100)]
    public void Constructor_AcceptsBoundaryYears(int year)
    {
        var period = new ReportingPeriod(
            year,
            new DateOnly(year, 1, 1),
            new DateOnly(year, 12, 31));

        Assert.Equal(year, period.Year);
    }

    [Fact]
    public void Constructor_RejectsEndDateBeforeStartDate()
    {
        Assert.Throws<ArgumentException>(
            () => new ReportingPeriod(
                2026,
                new DateOnly(2026, 12, 31),
                new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Constructor_AcceptsSameStartAndEndDate()
    {
        var date = new DateOnly(2026, 6, 15);

        var period = new ReportingPeriod(2026, date, date);

        Assert.Equal(date, period.StartDate);
        Assert.Equal(date, period.EndDate);
    }

    [Fact]
    public void Close_SetsPeriodToClosed()
    {
        var period = new ReportingPeriod(
            2026,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31));

        period.Close();

        Assert.False(period.IsOpen);
        Assert.NotNull(period.UpdatedAtUtc);
    }

    [Fact]
    public void Reopen_SetsPeriodToOpen()
    {
        var period = new ReportingPeriod(
            2026,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31));

        period.Close();
        period.Reopen();

        Assert.True(period.IsOpen);
        Assert.NotNull(period.UpdatedAtUtc);
    }
}
