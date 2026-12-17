using EmployeeLeaveManagement.Domain.Leave;
using Xunit;

namespace EmployeeLeaveManagement.IntegrationTests;

public sealed class WorkingDayTests
{
    [Fact]
    public void CountsBothEndpointsAndExcludesWeekendsAndHolidaysAcrossYears()
    {
        var days = WorkingDays.CountByYear(new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 4),
            new HashSet<DateOnly> { new(2027, 1, 1), new(2027, 1, 3) });

        Assert.Equal(2, days.Count);
        Assert.Equal(1, days[2026]);
        Assert.Equal(1, days[2027]);
    }

    [Fact]
    public void WeekendOnlyRangeHasNoWorkingDays()
    {
        Assert.Empty(WorkingDays.CountByYear(new DateOnly(2027, 1, 2), new DateOnly(2027, 1, 3),
            new HashSet<DateOnly>()));
    }

    [Fact]
    public void ReversedRangeIsInvalid()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorkingDays.CountByYear(
            new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 1), new HashSet<DateOnly>()));
    }

    [Fact]
    public void ALeaveBalanceRejectsNegativeEntitlement()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LeaveBalance(Guid.NewGuid(), 1, 2027, -1));
    }
}
