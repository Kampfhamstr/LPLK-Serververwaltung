namespace LPLK_Welcome;

internal static class FestivalGreetings
{
    private static readonly TimeZoneInfo? Berlin =
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Berlin", out var iana) ? iana :
        TimeZoneInfo.TryFindSystemTimeZoneById("W. Europe Standard Time", out var windows) ? windows : null;

    internal static bool TimeZoneReady => Berlin is not null;

    internal static string ForInstant(DateTimeOffset now) =>
        Berlin is null ? "" : ForDate(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Berlin).DateTime));

    // The date ranges and Valentine's priority match web-assets/festival-calendar.js.
    internal static string ForDate(DateOnly date)
    {
        int year = date.Year;
        if (date.Month == 1 && date.Day <= 2) return "Frohes neues Jahr!";
        if (date is { Month: 2, Day: 14 }) return "Schönen Valentinstag!";

        DateOnly easter = EasterSunday(year);
        if (date >= easter.AddDays(-52) && date <= easter.AddDays(-47)) return "Viel Spaß beim Karneval!";
        if (date >= easter.AddDays(-2) && date <= easter.AddDays(1)) return "Frohe Ostern!";
        if (date is { Month: 10, Day: 31 }) return "Happy Halloween!";

        var november = new DateOnly(year, 11, 1);
        int daysToThursday = ((int)DayOfWeek.Thursday - (int)november.DayOfWeek + 7) % 7;
        if (date == november.AddDays(daysToThursday + 21)) return "Happy Thanksgiving!";

        var christmas = new DateOnly(year, 12, 25);
        int daysSinceSunday = christmas.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)christmas.DayOfWeek;
        DateOnly firstAdvent = christmas.AddDays(-daysSinceSunday - 21);
        if (date >= firstAdvent && date <= christmas.AddDays(-2)) return "Eine schöne Adventszeit!";
        if (date.Month == 12 && date.Day is >= 24 and <= 30) return "Frohe Weihnachten!";
        if (date is { Month: 12, Day: 31 }) return "Guten Rutsch ins neue Jahr!";
        return "";
    }

    private static DateOnly EasterSunday(int year)
    {
        int metonicYear = year % 19;
        int century = year / 100;
        int yearOfCentury = year % 100;
        int centuryLeapYears = century / 4;
        int centuryRemainder = century % 4;
        int solarCorrection = (century + 8) / 25;
        int lunarCorrection = (century - solarCorrection + 1) / 3;
        int paschalMoon = (19 * metonicYear + century - centuryLeapYears - lunarCorrection + 15) % 30;
        int sundayOffset = (32 + 2 * centuryRemainder + 2 * (yearOfCentury / 4) - paschalMoon - yearOfCentury % 4) % 7;
        int exception = (metonicYear + 11 * paschalMoon + 22 * sundayOffset) / 451;
        int dateIndex = paschalMoon + sundayOffset - 7 * exception + 114;
        return new DateOnly(year, dateIndex / 31, dateIndex % 31 + 1);
    }
}
