using WakeUp.Core.Entities;
using WakeUp.Core.Enums;
using WakeUp.Core.Utilities;

namespace WakeUp.Tests;

public class AlarmScheduleCalculatorTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    [Fact]
    public void CalculateNextOccurrence_OnceInFuture_ReturnsExactTime()
    {
        var now = new DateTimeOffset(2026, 5, 10, 6, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 10),
            AlarmTime = new TimeOnly(7, 30),
            RepeatType = RepeatType.Once,
            IsEnabled = true
        };

        var next = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc);

        Assert.Equal(new DateTimeOffset(2026, 5, 10, 7, 30, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void CalculateNextOccurrence_OnceInPast_ReturnsNull()
    {
        var now = new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 10),
            AlarmTime = new TimeOnly(7, 30),
            RepeatType = RepeatType.Once,
            IsEnabled = true
        };

        Assert.Null(AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc));
    }

    [Fact]
    public void CalculateNextOccurrence_DailyAfterTodayTime_ReturnsTomorrow()
    {
        var now = new DateTimeOffset(2026, 5, 10, 8, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 1),
            AlarmTime = new TimeOnly(7, 0),
            RepeatType = RepeatType.Daily,
            IsEnabled = true
        };

        var next = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc);

        Assert.Equal(new DateTimeOffset(2026, 5, 11, 7, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void CalculateNextOccurrence_WeekdaysOnFridayEvening_SkipsToMonday()
    {
        // 2026-05-08 is Friday
        var now = new DateTimeOffset(2026, 5, 8, 12, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 1),
            AlarmTime = new TimeOnly(7, 0),
            RepeatType = RepeatType.Weekdays,
            IsEnabled = true
        };

        var next = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc);

        Assert.Equal(new DateTimeOffset(2026, 5, 11, 7, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void CalculateNextOccurrence_WeekendsOnMonday_SkipsToSaturday()
    {
        // 2026-05-11 is Monday
        var now = new DateTimeOffset(2026, 5, 11, 8, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 1),
            AlarmTime = new TimeOnly(9, 0),
            RepeatType = RepeatType.Weekends,
            IsEnabled = true
        };

        var next = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc);

        Assert.Equal(new DateTimeOffset(2026, 5, 16, 9, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void CalculateNextOccurrence_CustomDays_PicksNextSelectedWeekday()
    {
        // 2026-05-11 is Monday; custom Wed,Fri -> Wednesday 2026-05-13
        var now = new DateTimeOffset(2026, 5, 11, 8, 0, 0, TimeSpan.Zero);
        var alarm = new Alarm
        {
            AlarmDate = new DateOnly(2026, 5, 1),
            AlarmTime = new TimeOnly(6, 45),
            RepeatType = RepeatType.Custom,
            RepeatDays = RepeatDaysHelper.Serialize(new[] { DayOfWeek.Wednesday, DayOfWeek.Friday }),
            IsEnabled = true
        };

        var next = AlarmScheduleCalculator.CalculateNextOccurrence(alarm, now, Utc);

        Assert.Equal(new DateTimeOffset(2026, 5, 13, 6, 45, 0, TimeSpan.Zero), next);
        Assert.Equal("Wed, Fri", RepeatDaysHelper.FormatDisplay(alarm.RepeatType, alarm.RepeatDays));
    }
}
