using System;
using System.Collections.Generic;
using System.Globalization;
using Waqt.Models;

namespace Waqt.Services;

/// <summary>
/// Pure C# astronomical prayer time calculator (Jean Meeus / PrayTimes equations).
/// Used automatically as an offline fallback when both the AlAdhan API and disk cache are unavailable.
/// </summary>
public static class OfflinePrayerCalculator
{
    private readonly record struct MethodParams(
        double FajrAngle,
        double? IshaAngle,
        int? IshaMinutesAfterMaghrib,
        int SunriseOffsetMin = 0,
        int DhuhrOffsetMin = 0,
        int AsrOffsetMin = 0,
        int MaghribOffsetMin = 0);

    private static readonly UmAlQuraCalendar HijriCalendar = new();

    private static readonly string[] HijriMonthNames =
    [
        "Muharram",
        "Safar",
        "Rabi' al-Awwal",
        "Rabi' al-Thani",
        "Jumada al-Ula",
        "Jumada al-Akhirah",
        "Rajab",
        "Sha'ban",
        "Ramadan",
        "Shawwal",
        "Dhu al-Qi'dah",
        "Dhu al-Hijjah"
    ];

    public static MonthlySchedule? CalculateMonthlySchedule(AppSettings settings, int year, int month)
    {
        double? lat = null;
        double? lon = null;

        if (settings.Latitude.HasValue && settings.Longitude.HasValue &&
            QiblaService.IsValidCoordinate(settings.Latitude.Value, settings.Longitude.Value))
        {
            lat = settings.Latitude.Value;
            lon = settings.Longitude.Value;
        }
        else
        {
            var known = QiblaService.GetKnownCoordinates(settings.City);
            if (known.HasValue && QiblaService.IsValidCoordinate(known.Value.Lat, known.Value.Lng))
            {
                lat = known.Value.Lat;
                lon = known.Value.Lng;
            }
        }

        if (!lat.HasValue || !lon.HasValue)
        {
            return null;
        }

        return CalculateMonthlySchedule(
            settings.City,
            settings.Country,
            lat.Value,
            lon.Value,
            settings.CalculationMethod,
            settings.AsrJuristic,
            year,
            month);
    }

    public static MonthlySchedule CalculateMonthlySchedule(
        string city,
        string country,
        double latitude,
        double longitude,
        int methodId,
        int asrSchool,
        int year,
        int month,
        TimeZoneInfo? timeZone = null)
    {
        timeZone ??= TimeZoneInfo.Local;
        MethodParams method = GetMethodParams(methodId);
        int daysInMonth = DateTime.DaysInMonth(year, month);

        var schedule = new MonthlySchedule
        {
            City = city,
            Country = country,
            Timezone = timeZone.Id,
            Latitude = latitude,
            Longitude = longitude,
            Year = year,
            Month = month,
            IsCalculatedFallback = true
        };

        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
            double tzHours = timeZone.GetUtcOffset(date.AddHours(12)).TotalHours;
            HijriDateInfo hijri = GetHijriInfo(date);
            bool isRamadan = hijri.Month == "Ramadan";

            List<PrayerTime> prayers = CalculateDay(date, latitude, longitude, tzHours, method, asrSchool, isRamadan);
            schedule.Days.Add(new DailySchedule
            {
                Date = date,
                Timezone = timeZone.Id,
                Hijri = hijri,
                Prayers = prayers
            });
        }

        return schedule;
    }

    private static MethodParams GetMethodParams(int methodId) => methodId switch
    {
        1 => new MethodParams(18.0, 18.0, null),                                  // Karachi
        2 => new MethodParams(15.0, 15.0, null),                                  // ISNA
        3 => new MethodParams(18.0, 17.0, null),                                  // MWL
        4 => new MethodParams(18.5, null, 90),                                    // Umm al-Qura (120 min in Ramadan)
        5 => new MethodParams(19.5, 17.5, null),                                  // Egyptian
        13 => new MethodParams(18.0, 17.0, null, -7, 5, 4, 7),                    // Diyanet (Turkey)
        _ => new MethodParams(18.0, 17.0, null)                                   // MWL fallback
    };

    private static List<PrayerTime> CalculateDay(
        DateTime date,
        double latitude,
        double longitude,
        double tzHours,
        MethodParams method,
        int asrSchool,
        bool isRamadan)
    {
        double jd = ToJulianDate(date.Year, date.Month, date.Day) - (longitude / (15.0 * 24.0));

        // Initial seed times in fractional days (PrayTimes standard)
        double tFajr = 5.0 / 24.0;
        double tSunrise = 6.0 / 24.0;
        double tDhuhr = 12.0 / 24.0;
        double tAsr = 13.0 / 24.0;
        double tSunset = 18.0 / 24.0;
        double tIsha = 18.0 / 24.0;

        // Two-pass refinement converges to sub-minute accuracy
        for (int pass = 0; pass < 2; pass++)
        {
            double fajr = SunAngleTime(jd + tFajr, latitude, method.FajrAngle, isMorning: true);
            double sunrise = SunAngleTime(jd + tSunrise, latitude, 0.833, isMorning: true);
            double dhuhr = MidDay(jd + tDhuhr);
            double asrFactor = asrSchool == 1 ? 2.0 : 1.0; // 1 = Hanafi, 0 = Standard
            double asr = AsrTime(jd + tAsr, latitude, asrFactor);
            double sunset = SunAngleTime(jd + tSunset, latitude, 0.833, isMorning: false);
            double isha = method.IshaAngle.HasValue
                ? SunAngleTime(jd + tIsha, latitude, method.IshaAngle.Value, isMorning: false)
                : sunset + ((isRamadan ? 120.0 : method.IshaMinutesAfterMaghrib!.Value) / 60.0);

            tFajr = double.IsNaN(fajr) ? tFajr : fajr / 24.0;
            tSunrise = double.IsNaN(sunrise) ? tSunrise : sunrise / 24.0;
            tDhuhr = dhuhr / 24.0;
            tAsr = double.IsNaN(asr) ? tAsr : asr / 24.0;
            tSunset = double.IsNaN(sunset) ? tSunset : sunset / 24.0;
            tIsha = double.IsNaN(isha) ? tIsha : isha / 24.0;
        }

        // Convert solar times to local clock hours
        double fajrH = tFajr * 24.0 + tzHours - longitude / 15.0;
        double sunriseH = tSunrise * 24.0 + tzHours - longitude / 15.0;
        double dhuhrH = tDhuhr * 24.0 + tzHours - longitude / 15.0;
        double asrH = tAsr * 24.0 + tzHours - longitude / 15.0;
        double maghribH = tSunset * 24.0 + tzHours - longitude / 15.0;
        double ishaH = tIsha * 24.0 + tzHours - longitude / 15.0;

        // Recompute high-latitude twilight checks directly (angle-based fallback: angle/60 of night)
        double nightHours = NormalizeHours(sunriseH + 24.0 - maghribH);
        if (double.IsNaN(SunAngleTime(jd + tFajr, latitude, method.FajrAngle, isMorning: true)) ||
            NormalizeHours(sunriseH - fajrH) > nightHours * (method.FajrAngle / 60.0))
        {
            fajrH = sunriseH - nightHours * (method.FajrAngle / 60.0);
        }

        if (method.IshaAngle.HasValue)
        {
            double ishaAngle = method.IshaAngle.Value;
            if (double.IsNaN(SunAngleTime(jd + tIsha, latitude, ishaAngle, isMorning: false)) ||
                NormalizeHours(ishaH - maghribH) > nightHours * (ishaAngle / 60.0))
            {
                ishaH = maghribH + nightHours * (ishaAngle / 60.0);
            }
        }
        else
        {
            ishaH = maghribH + (isRamadan ? 120.0 : method.IshaMinutesAfterMaghrib!.Value) / 60.0;
        }

        // Apply method-specific safety offsets (e.g., Diyanet)
        sunriseH += method.SunriseOffsetMin / 60.0;
        dhuhrH += method.DhuhrOffsetMin / 60.0;
        asrH += method.AsrOffsetMin / 60.0;
        maghribH += method.MaghribOffsetMin / 60.0;

        return
        [
            new PrayerTime { Type = PrayerType.Fajr,    Time = HoursToTimeOnly(fajrH) },
            new PrayerTime { Type = PrayerType.Sunrise, Time = HoursToTimeOnly(sunriseH) },
            new PrayerTime { Type = PrayerType.Dhuhr,   Time = HoursToTimeOnly(dhuhrH) },
            new PrayerTime { Type = PrayerType.Asr,     Time = HoursToTimeOnly(asrH) },
            new PrayerTime { Type = PrayerType.Maghrib, Time = HoursToTimeOnly(maghribH) },
            new PrayerTime { Type = PrayerType.Isha,    Time = HoursToTimeOnly(ishaH) }
        ];
    }

    private static double ToJulianDate(int year, int month, int day)
    {
        if (month <= 2)
        {
            year -= 1;
            month += 12;
        }
        double A = Math.Floor(year / 100.0);
        double B = 2.0 - A + Math.Floor(A / 4.0);
        return Math.Floor(365.25 * (year + 4716)) + Math.Floor(30.6001 * (month + 1)) + day + B - 1524.5;
    }

    private static (double DeclinationDeg, double EquationOfTimeHours) SunPosition(double jd)
    {
        double D = jd - 2451545.0;
        double g = NormalizeDegrees(357.529 + 0.98560028 * D);
        double q = NormalizeDegrees(280.459 + 0.98564736 * D);
        double L = NormalizeDegrees(q + 1.915 * SinDeg(g) + 0.020 * SinDeg(2.0 * g));
        double e = 23.439 - 0.00000036 * D;

        double RA = Atan2Deg(CosDeg(e) * SinDeg(L), CosDeg(L)) / 15.0;
        double eqt = q / 15.0 - NormalizeHours(RA);
        double decl = AsinDeg(SinDeg(e) * SinDeg(L));
        return (decl, eqt);
    }

    private static double MidDay(double jd)
    {
        double eqt = SunPosition(jd).EquationOfTimeHours;
        return NormalizeHours(12.0 - eqt);
    }

    private static double SunAngleTime(double jd, double latitudeDeg, double angleDeg, bool isMorning)
    {
        double decl = SunPosition(jd).DeclinationDeg;
        double noon = MidDay(jd);

        double numerator = -SinDeg(angleDeg) - SinDeg(decl) * SinDeg(latitudeDeg);
        double denominator = CosDeg(decl) * CosDeg(latitudeDeg);
        if (Math.Abs(denominator) < 1e-10) return double.NaN;

        double cosH = numerator / denominator;
        if (cosH < -1.0 || cosH > 1.0) return double.NaN;

        double t = AcosDeg(cosH) / 15.0;
        return noon + (isMorning ? -t : t);
    }

    private static double AsrTime(double jd, double latitudeDeg, double shadowFactor)
    {
        double decl = SunPosition(jd).DeclinationDeg;
        double angle = -AcotDeg(shadowFactor + Math.Tan(DegToRad(Math.Abs(latitudeDeg - decl))));
        return SunAngleTime(jd, latitudeDeg, angle, isMorning: false);
    }

    private static HijriDateInfo GetHijriInfo(DateTime date)
    {
        try
        {
            int hDay = HijriCalendar.GetDayOfMonth(date);
            int hMonth = HijriCalendar.GetMonth(date);
            int hYear = HijriCalendar.GetYear(date);
            string monthName = (hMonth >= 1 && hMonth <= 12) ? HijriMonthNames[hMonth - 1] : string.Empty;
            return new HijriDateInfo
            {
                Day = hDay.ToString(CultureInfo.InvariantCulture),
                Month = monthName,
                Year = hYear.ToString(CultureInfo.InvariantCulture),
                Designation = "AH",
                FormattedDate = $"{hDay} {monthName} {hYear}"
            };
        }
        catch
        {
            return new HijriDateInfo();
        }
    }

    private static TimeOnly HoursToTimeOnly(double hours)
    {
        double normalized = NormalizeHours(hours);
        int totalMinutes = (int)Math.Round(normalized * 60.0) % (24 * 60);
        if (totalMinutes < 0) totalMinutes += 24 * 60;
        return new TimeOnly(totalMinutes / 60, totalMinutes % 60);
    }

    private static double DegToRad(double d) => d * Math.PI / 180.0;
    private static double RadToDeg(double r) => r * 180.0 / Math.PI;
    private static double SinDeg(double d) => Math.Sin(DegToRad(d));
    private static double CosDeg(double d) => Math.Cos(DegToRad(d));
    private static double AsinDeg(double x) => RadToDeg(Math.Asin(Math.Clamp(x, -1.0, 1.0)));
    private static double AcosDeg(double x) => RadToDeg(Math.Acos(Math.Clamp(x, -1.0, 1.0)));
    private static double Atan2Deg(double y, double x) => RadToDeg(Math.Atan2(y, x));
    private static double AcotDeg(double x) => RadToDeg(Math.Atan(1.0 / x));
    private static double NormalizeDegrees(double d) => d - 360.0 * Math.Floor(d / 360.0);
    private static double NormalizeHours(double h) => h - 24.0 * Math.Floor(h / 24.0);
}
