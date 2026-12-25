using WakeUp.Core.Entities;
using WakeUp.Core.Enums;

namespace WakeUp.Core.Utilities;

public static class AlarmScheduleCalculator
{
    public static DateTimeOffset? CalculateNextOccurrence(
        Alarm alarm,
        DateTimeOffset referenceTime,
        TimeZoneInfo? timeZone = null,
        bool inclusiveOfReference = false)
    {
        if (!alarm.IsEnabled)
            return null;

        var tz = timeZone ?? TimeZoneInfo.Local;
        var localNow = TimeZoneInfo.ConvertTime(referenceTime, tz);
        var localDateNow = DateOnly.FromDateTime(localNow.DateTime);
        var localTimeNow = TimeOnly.FromDateTime(localNow.DateTime);

        if (alarm.RepeatType == RepeatType.Once)
        {
            var candidate = ToDateTimeOffset(alarm.AlarmDate, alarm.AlarmTime, tz);
            if (inclusiveOfReference ? candidate >= referenceTime : candidate > referenceTime)
                return candidate.ToUniversalTime();

            return null;
        }

        var allowedDays = GetAllowedDays(alarm.RepeatType, alarm.RepeatDays);
        if (allowedDays.Count == 0)
        {
            var candidate = ToDateTimeOffset(alarm.AlarmDate, alarm.AlarmTime, tz);
            return (inclusiveOfReference ? candidate >= referenceTime : candidate > referenceTime)
                ? candidate.ToUniversalTime()
                : null;
        }

        // Start searching from the later of today or the alarm's start date
        var startDate = alarm.AlarmDate > localDateNow ? alarm.AlarmDate : localDateNow;
        for (var offset = 0; offset <= 8; offset++)
        {
            var date = startDate.AddDays(offset);
            if (!allowedDays.Contains(date.DayOfWeek))
                continue;

            var candidate = ToDateTimeOffset(date, alarm.AlarmTime, tz);
            if (inclusiveOfReference ? candidate >= referenceTime : candidate > referenceTime)
                return candidate.ToUniversalTime();
        }

        return null;
    }

    public static bool IsScheduledForDate(Alarm alarm, DateOnly date)
    {
        if (!alarm.IsEnabled)
            return false;

        if (alarm.RepeatType == RepeatType.Once)
            return alarm.AlarmDate == date;

        if (date < alarm.AlarmDate)
            return false;

        var allowedDays = GetAllowedDays(alarm.RepeatType, alarm.RepeatDays);
        return allowedDays.Contains(date.DayOfWeek);
    }

    public static IReadOnlyCollection<DayOfWeek> GetAllowedDays(RepeatType repeatType, string? repeatDays)
    {
        return repeatType switch
        {
            RepeatType.Daily => new[]
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
            },
            RepeatType.Weekdays => new[]
            {
                DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                DayOfWeek.Thursday, DayOfWeek.Friday
            },
            RepeatType.Weekends => new[]
            {
                DayOfWeek.Saturday, DayOfWeek.Sunday
            },
            RepeatType.Custom => RepeatDaysHelper.Parse(repeatDays),
            _ => Array.Empty<DayOfWeek>()
        };
    }

    public static DateTimeOffset ToDateTimeOffset(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);

        // Handle DST invalid (spring-forward gap) times gracefully by advancing to the next valid instant.
        if (timeZone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1);
        }

        var offset = timeZone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset);
    }
}
