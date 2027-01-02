/*
	Icod.CoreUtils.Shared
	Shared support library for the Icod.CoreUtils command suite.
	Copyright (C) 2026  Timothy J. Bruce <uniblab@hotmail.com>
*/

/*
	This program is free software: you can redistribute it and/or modify
	it under the terms of the GNU Lesser General Public License as published by
	the Free Software Foundation, either version 3 of the License, or
	(at your option) any later version.

	This program is distributed in the hope that it will be useful,
	but WITHOUT ANY WARRANTY; without even the implied warranty of
	MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	GNU Lesser General Public License for more details.

	You should have received a copy of the GNU Lesser General Public License
	along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System.Globalization;

namespace Icod.CoreUtils.Shared.Time;

/// <summary>
/// Represents date parse result.
/// </summary>
/// <param name="Success">The success value.</param>
/// <param name="Value">The value value.</param>
/// <param name="TimeZone">The time zone value.</param>
/// <param name="Diagnostic">The diagnostic value.</param>
public sealed record DateParseResult(
    bool Success,
    DateTimeOffset Value,
    TimeZoneInfo TimeZone,
    string Diagnostic
);

/// <summary>
/// Provides gnu date parser operations.
/// </summary>
public static class GnuDateParser
{
    /// <summary>
    /// Performs the parse operation.
    /// </summary>
    public static DateParseResult Parse(
        string input,
        DateTimeOffset baseTime,
        TimeZoneInfo defaultTimeZone
    )
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(defaultTimeZone);

        var text = input.Trim();
        var timeZone = defaultTimeZone;
        var zoneEnd = FindTimeZoneEnd(text);
        if (zoneEnd >= 0)
        {
            var zoneName = text[4..zoneEnd];
            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(zoneName);
                text = text[(zoneEnd + 1)..].TrimStart();
            }
            catch (TimeZoneNotFoundException)
            {
                return Failure(baseTime, defaultTimeZone, String.Concat("unknown time zone: ", zoneName));
            }
            catch (InvalidTimeZoneException)
            {
                return Failure(baseTime, defaultTimeZone, String.Concat("invalid time zone: ", zoneName));
            }
        }

        var zonedBase = TimeZoneInfo.ConvertTime(baseTime, timeZone);
        if (String.IsNullOrEmpty(text))
        {
            var start = AtLocalTime(zonedBase.Date, timeZone);
            return Success(start, timeZone, "empty date denotes the start of today");
        }

        if (text[0] == '@'
            && Decimal.TryParse(
                text.AsSpan(1),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var epochSeconds))
        {
            try
            {
                var ticks = Decimal.ToInt64(epochSeconds * TimeSpan.TicksPerSecond);
                var value = DateTimeOffset.UnixEpoch.AddTicks(ticks);
                return Success(value, timeZone, "parsed seconds since the Unix epoch");
            }
            catch (OverflowException)
            {
                return Failure(baseTime, timeZone, "epoch value is outside the supported range");
            }
            catch (ArgumentOutOfRangeException)
            {
                return Failure(baseTime, timeZone, "epoch value is outside the supported range");
            }
        }

        switch (text.ToLowerInvariant())
        {
            case "now":
                return Success(baseTime, timeZone, "parsed current date and time");
            case "today":
            case "midnight":
                return Success(AtLocalTime(zonedBase.Date, timeZone), timeZone, "parsed start of today");
            case "noon":
                return Success(AtLocalTime(zonedBase.Date.AddHours(12.0), timeZone), timeZone, "parsed noon today");
            case "yesterday":
                return Success(AtLocalTime(zonedBase.Date.AddDays(-1.0), timeZone), timeZone, "parsed yesterday");
            case "tomorrow":
                return Success(AtLocalTime(zonedBase.Date.AddDays(1.0), timeZone), timeZone, "parsed tomorrow");
        }

        var next = text.StartsWith("next", StringComparison.OrdinalIgnoreCase);
        if (text.Length > 5 && Char.IsWhiteSpace(text[4])
            && (next || text.StartsWith("last", StringComparison.OrdinalIgnoreCase))
            && TryParseWeekday(text[5..].TrimStart(), out var weekday))
        {
            var direction = next ? 1 : -1;
            var date = zonedBase.Date;
            do
            {
                date = date.AddDays(direction);
            }
            while (date.DayOfWeek != weekday);

            return Success(AtLocalTime(date, timeZone), timeZone, "parsed relative weekday");
        }

        try
        {
            if (ParseRelative(text, zonedBase) is DateTimeOffset relative)
            {
                return Success(relative, timeZone, "parsed relative date expression");
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            return Failure(baseTime, timeZone, "relative date is outside the supported range");
        }

        var hasExplicitOffset = HasExplicitOffset(text);
        foreach (var culture in new[] { CultureInfo.CurrentCulture, CultureInfo.InvariantCulture })
        {
            if (hasExplicitOffset
                && DateTimeOffset.TryParse(
                    text,
                    culture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out var parsedOffset))
            {
                return Success(parsedOffset, timeZone, "parsed calendar date and time with explicit offset");
            }

            if (DateTime.TryParse(
                text,
                culture,
                DateTimeStyles.AllowWhiteSpaces,
                out var parsedDateTime))
            {
                var unspecified = DateTime.SpecifyKind(parsedDateTime, DateTimeKind.Unspecified);
                return Success(AtLocalTime(unspecified, timeZone), timeZone, "parsed local calendar date and time");
            }
        }

        return Failure(baseTime, timeZone, "unrecognized date expression");
    }

    private static int FindTimeZoneEnd(string text)
    {
        if (text.Length < 5 || !text.StartsWith("TZ=", StringComparison.Ordinal)
            || text[3] is not ('\'' or '"'))
        {
            return -1;
        }

        var end = text.IndexOf(text[3], 4);
        return end < 0 || text.AsSpan(4, end - 4).Contains('\n') ? -1 : end;
    }

    private static DateTimeOffset? ParseRelative(string text, DateTimeOffset value)
    {
        var index = text[0] is '+' or '-' ? 1 : 0;
        while (index < text.Length && Char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        if (!Int32.TryParse(text.AsSpan(0, index), NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var amount))
        {
            return null;
        }

        var unit = text.AsSpan(index).TrimStart();
        if (unit.Length > 3 && Char.IsWhiteSpace(unit[^4])
            && unit.EndsWith("ago", StringComparison.OrdinalIgnoreCase))
        {
            amount = -amount;
            unit = unit[..^3].TrimEnd();
        }

        return unit.ToString().ToLowerInvariant() switch
        {
            "second" or "seconds" => value.AddSeconds(amount),
            "minute" or "minutes" => value.AddMinutes(amount),
            "hour" or "hours" => value.AddHours(amount),
            "day" or "days" => value.AddDays(amount),
            "week" or "weeks" => value.AddDays(amount * 7.0),
            "month" or "months" => value.AddMonths(amount),
            "year" or "years" => value.AddYears(amount),
            _ => null,
        };
    }

    private static DateTimeOffset AtLocalTime(DateTime dateTime, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
        if (timeZone.IsInvalidTime(unspecified))
        {
            unspecified = unspecified.AddHours(1.0);
        }

        var offset = timeZone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset);
    }

    private static bool HasExplicitOffset(string value)
    {
        if (value.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var length = value.Length >= 3 && value[^3] == ':' ? 6 : 5;
        if (value.Length < length)
        {
            return false;
        }

        var offset = value.AsSpan(value.Length - length);
        return (offset[0] is '+' or '-')
            && Char.IsDigit(offset[1]) && Char.IsDigit(offset[2])
            && Char.IsDigit(offset[^2]) && Char.IsDigit(offset[^1]);
    }

    private static bool TryParseWeekday(string value, out DayOfWeek day)
    {
        for (var index = 0; index < 7; index++)
        {
            var candidate = (DayOfWeek)index;
            if (String.Equals(value, candidate.ToString(), StringComparison.OrdinalIgnoreCase)
                || String.Equals(
                    value,
                    CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedDayName(candidate),
                    StringComparison.OrdinalIgnoreCase
                ))
            {
                day = candidate;
                return true;
            }
        }

        day = default;
        return false;
    }

    private static DateParseResult Success(
        DateTimeOffset value,
        TimeZoneInfo timeZone,
        string diagnostic
    ) => new(true, value, timeZone, diagnostic);

    private static DateParseResult Failure(
        DateTimeOffset value,
        TimeZoneInfo timeZone,
        string diagnostic
    ) => new(false, value, timeZone, diagnostic);
}
