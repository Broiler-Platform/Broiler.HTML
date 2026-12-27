using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Broiler.HTML.Dom.Parse;

/// <summary>The text that an <c>input</c> shows for its value, which is not always the value itself.</summary>
internal static partial class FieldText
{
    private const char Bullet = '\u2022';

    /// <summary>
    /// The text that an <c>input</c> of <paramref name="type"/> shows for <paramref name="value"/>. A password has a bullet for
    /// each of its characters (HTML §4.10.5.1.6), and a date or a time is written as the user's culture has it, as in browsers.
    /// A value that is no date is none, and shows no text (the value sanitization algorithms of §4.10.5.1.7 to §4.10.5.1.11).
    /// </summary>
    internal static string Of(string type, string value) => type switch
    {
        // An accent or a part of an emoji is no character of its own.
        "password" => new string(Bullet, new StringInfo(value.ReplaceLineEndings(string.Empty)).LengthInTextElements),
        "date" => ParseDate(value, "yyyy-MM-dd") is { } date ? Format(date, static format => DatePattern(format), value) : string.Empty,
        "month" => ParseDate(value, "yyyy-MM") is { } month ? Format(month, static format => format.YearMonthPattern, value) : string.Empty,
        "week" => WeekOf(value),
        "time" => ParseTime(value) is { } time ? Format(time, format => TimePattern(format, SecondsOf(value)), value) : string.Empty,
        "datetime-local" => ParseDateAndTime(value) is { } moment
            ? Format(moment, format => DatePattern(format) + " " + TimePattern(format, SecondsOf(value)), value)
            : string.Empty,
        _ => value,
    };

    /// <summary>How many characters the seconds in <paramref name="value"/> add to a time. Without any, they are not shown.</summary>
    internal static int LengthOfSeconds(string type, string value) =>
        type is "time" or "datetime-local" && Of(type, value).Length > 0
            ? SecondsOf(value) switch { Seconds.None => 0, Seconds.Whole => 3, _ => 7 }
            : 0;

    private enum Seconds { None, Whole, WithFraction }

    private static DateTime? ParseDate(string value, string pattern) =>
        DateTime.TryParseExact(value, pattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static DateTime? ParseTime(string value) =>
        TimeSyntax().IsMatch(value) && TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var time)
            ? new DateTime(2000, 1, 1).Add(time) : null;

    private static DateTime? ParseDateAndTime(string value) =>
        value.Length > 11 && value[10] is 'T' or ' ' &&
        ParseDate(value[..10], "yyyy-MM-dd") is { } date && ParseTime(value[11..]) is { } time
            ? date.Add(time.TimeOfDay) : null;

    private static Seconds SecondsOf(string value) =>
        ParseTime(value.Length > 11 && value[10] is ('T' or ' ') ? value[11..] : value) is not { } time ? Seconds.None
            : time.Millisecond > 0 ? Seconds.WithFraction
            : time.Second > 0 ? Seconds.Whole
            : Seconds.None;

    /// <summary>
    /// .NET has no word for a week, so there is one in English only. Others see the value, as in browsers that know no weeks.
    /// </summary>
    private static string WeekOf(string value)
    {
        if (!WeekSyntax().IsMatch(value))
            return string.Empty;

        int year = int.Parse(value.AsSpan(0, 4), CultureInfo.InvariantCulture);
        int week = int.Parse(value.AsSpan(6), CultureInfo.InvariantCulture);
        if (year < 1 || week < 1 || week > ISOWeek.GetWeeksInYear(year))
            return string.Empty;

        return CultureInfo.CurrentCulture.TwoLetterISOLanguageName is "en" or "iv" ? $"Week {value[6..]}, {value[..4]}" : value;
    }

    /// <summary>
    /// Writes <paramref name="moment"/> in the user's culture. The calendar is always the Gregorian one, as in browsers. A
    /// culture without it has the value.
    /// </summary>
    private static string Format(DateTime moment, Func<DateTimeFormatInfo, string> pattern, string value)
    {
        var culture = CultureInfo.CurrentCulture;
        if (culture.Calendar is not GregorianCalendar)
        {
            if (culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is not { } gregorian)
                return value;

            culture = (CultureInfo)culture.Clone();
            culture.DateTimeFormat.Calendar = gregorian;
        }

        // Few fonts have the narrow space that some cultures put before AM and PM.
        return moment.ToString(pattern(culture.DateTimeFormat), culture).Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    /// <summary>The short date of a culture, with all digits of each number, as browsers have it.</summary>
    private static string DatePattern(DateTimeFormatInfo format) =>
        PatternPart().Replace(format.ShortDatePattern, static part => part.Value[0] switch
        {
            'd' when part.Length < 3 => "dd",
            'M' when part.Length < 3 => "MM",
            'y' => "yyyy",
            _ => part.Value,
        });

    private static string TimePattern(DateTimeFormatInfo format, Seconds seconds)
    {
        string end = seconds switch
        {
            Seconds.None => string.Empty,
            Seconds.Whole => ":ss",
            _ => $":ss'{CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator}'fff",
        };
        return PatternPart().Replace(format.ShortTimePattern, part => part.Value[0] switch
        {
            'h' => "hh",
            'H' => "HH",
            'm' => "mm" + end,
            _ => part.Value,
        });
    }

    /// <summary>A quoted text in a pattern, or one of its numbers.</summary>
    [GeneratedRegex("'[^']*'|d+|M+|y+|h+|H+|m+")]
    private static partial Regex PatternPart();

    [GeneratedRegex(@"\A([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9](\.[0-9]{1,3})?)?\z")]
    private static partial Regex TimeSyntax();

    [GeneratedRegex(@"\A[0-9]{4}-W[0-9]{2}\z")]
    private static partial Regex WeekSyntax();
}
