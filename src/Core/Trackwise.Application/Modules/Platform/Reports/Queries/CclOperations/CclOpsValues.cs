using System.Globalization;
using System.Text.RegularExpressions;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>Reads the values staff type on the CCL operations boards: day groups, times, temperatures, plates.</summary>
internal static partial class CclOpsValues
{
    private static readonly string[] Months =
        ["JANUARY", "FEBRUARY", "MARCH", "APRIL", "MAY", "JUNE", "JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER"];

    /// <summary>
    /// The day of a group such as "DECEMBER 3 2026 -THURSDAY" or "DECEMBER 3 -THURSDAY". Without a year,
    /// the year is the one that puts the day closest to <paramref name="near" /> (when the row was made).
    /// </summary>
    public static DateOnly? GroupDay(string? title, DateOnly near)
    {
        var m = GroupDayPattern().Match(title ?? "");
        if (!m.Success) return null;
        var month = Array.IndexOf(Months, m.Groups[1].Value.ToUpperInvariant()) + 1;
        var day = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        if (month == 0 || day is < 1 or > 31) return null;
        if (m.Groups[3].Success) return Safe(int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), month, day);
        return new[] { near.Year - 1, near.Year, near.Year + 1 }
            .Select(y => Safe(y, month, day))
            .Where(d => d is not null)
            .OrderBy(d => Math.Abs(d!.Value.DayNumber - near.DayNumber))
            .FirstOrDefault();
    }

    /// <summary>"09:15 AM", "21:05", "0915H" -> time of day.</summary>
    public static TimeOnly? Time(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().ToUpperInvariant();
        if (DateTime.TryParseExact(t, ["hh:mm tt", "h:mm tt", "HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return TimeOnly.FromDateTime(d);
        var m = CompactTime().Match(t);
        return m.Success && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) is var h and < 24 &&
               int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) is var mi and < 60
            ? new TimeOnly(h, mi)
            : null;
    }

    /// <summary>The leading number of "-9", "+1", "2.5°C", "12 kg"; null for "OFF" or blank.</summary>
    public static decimal? Number(string? text)
    {
        var m = LeadingNumber().Match((text ?? "").Replace(",", "", StringComparison.Ordinal));
        return m.Success && decimal.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    /// <summary>"4T" or "2T" from a unit name such as "IAG3727 (4T)"; null when not shown.</summary>
    public static string? TruckSize(string? unitName)
    {
        var m = TruckSizePattern().Match(unitName ?? "");
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() + "T" : null;
    }

    /// <summary>Minutes from <paramref name="from" /> to <paramref name="to" />, past midnight when needed.</summary>
    public static int Minutes(TimeOnly from, TimeOnly to)
    {
        var span = (int)(to - from).TotalMinutes;
        return span < 0 ? span + 24 * 60 : span;
    }

    private static DateOnly? Safe(int y, int m, int d) => d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : null;

    [GeneratedRegex(@"^\s*([A-Za-z]+)\s+(\d{1,2})(?:,?\s+(\d{4}))?")]
    private static partial Regex GroupDayPattern();

    [GeneratedRegex(@"^(\d{1,2}):?(\d{2})\s*H?$")]
    private static partial Regex CompactTime();

    [GeneratedRegex(@"^\s*([+-]?\d+(?:\.\d+)?)")]
    private static partial Regex LeadingNumber();

    [GeneratedRegex(@"\((\d+(?:\.\d+)?)\s*T\)", RegexOptions.IgnoreCase)]
    private static partial Regex TruckSizePattern();
}
