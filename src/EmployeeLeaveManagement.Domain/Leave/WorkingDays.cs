namespace EmployeeLeaveManagement.Domain.Leave;

public static class WorkingDays
{
    public static IReadOnlyDictionary<int, int> CountByYear(DateOnly start, DateOnly end, IReadOnlySet<DateOnly> holidays)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);

        var days = new SortedDictionary<int, int>();
        for (var dayNumber = start.DayNumber; dayNumber <= end.DayNumber; dayNumber++)
        {
            var date = DateOnly.FromDayNumber(dayNumber);
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(date))
            {
                days[date.Year] = days.GetValueOrDefault(date.Year) + 1;
            }
        }

        return days;
    }
}
