using WakeUp.Core.Enums;

namespace WakeUp.Core.Utilities;

public static class RepeatDaysHelper
{
    private static readonly (DayOfWeek Day, string Token)[] OrderedDays =
    {
        (DayOfWeek.Monday, "Mon"),
        (DayOfWeek.Tuesday, "Tue"),
        (DayOfWeek.Wednesday, "Wed"),
        (DayOfWeek.Thursday, "Thu"),
        (DayOfWeek.Friday, "Fri"),
        (DayOfWeek.Saturday, "Sat"),
        (DayOfWeek.Sunday, "Sun")
    };

    public static IReadOnlyList<DayOfWeek> Parse(string? repeatDays)
    {
        if (string.IsNullOrWhiteSpace(repeatDays))
            return Array.Empty<DayOfWeek>();

        var result = new HashSet<DayOfWeek>();
        var tokens = repeatDays.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var token in tokens)
        {
            if (Enum.TryParse<DayOfWeek>(token, ignoreCase: true, out var fullDay))
            {
                result.Add(fullDay);
                continue;
            }

            if (int.TryParse(token, out var intDay) && intDay is >= 0 and <= 6)
            {
                result.Add((DayOfWeek)intDay);
                continue;
            }

            var match = OrderedDays.FirstOrDefault(d => d.Token.Equals(token, StringComparison.OrdinalIgnoreCase));
            if (match.Token is not null)
            {
                result.Add(match.Day);
            }
        }

        return OrderedDays.Where(d => result.Contains(d.Day)).Select(d => d.Day).ToList();
    }

    public static string Serialize(IEnumerable<DayOfWeek> days)
    {
        var set = days.ToHashSet();
        return string.Join(",", OrderedDays.Where(d => set.Contains(d.Day)).Select(d => d.Token));
    }

    public static string FormatDisplay(RepeatType repeatType, string? repeatDays)
    {
        return repeatType switch
        {
            RepeatType.Once => "Once",
            RepeatType.Daily => "Every day",
            RepeatType.Weekdays => "Weekdays",
            RepeatType.Weekends => "Weekends",
            RepeatType.Custom => FormatCustom(Parse(repeatDays)),
            _ => "Once"
        };
    }

    private static string FormatCustom(IReadOnlyList<DayOfWeek> days)
    {
        if (days.Count == 0) return "Once";
        if (days.Count == 7) return "Every day";

        var set = days.ToHashSet();
        if (set.SetEquals(new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }))
            return "Weekdays";
        if (set.SetEquals(new[] { DayOfWeek.Saturday, DayOfWeek.Sunday }))
            return "Weekends";

        return string.Join(", ", OrderedDays.Where(d => set.Contains(d.Day)).Select(d => d.Token));
    }
}
