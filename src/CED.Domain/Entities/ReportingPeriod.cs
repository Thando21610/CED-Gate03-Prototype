using CED.Domain.Common;

namespace CED.Domain.Entities;

public class ReportingPeriod : Entity
{
    private ReportingPeriod() { }

    public ReportingPeriod(int year, DateOnly startDate, DateOnly endDate)
    {
        if (year < 2000 || year > 2100)
            throw new ArgumentOutOfRangeException(nameof(year));

        if (endDate < startDate)
            throw new ArgumentException("End date cannot be before start date.");

        Year = year;
        StartDate = startDate;
        EndDate = endDate;
        IsOpen = true;
    }

    public int Year { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public bool IsOpen { get; private set; }

    public void Close()
    {
        IsOpen = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Reopen()
    {
        IsOpen = true;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
