using System.Globalization;
using System.Text;
using static BibDoc.Values;

namespace BibDoc;

/// <summary>
/// Dates as ISO text, "YYYY-MM-DD": plain strings, so they compare, sort and print as they are.
/// The arithmetic is on day numbers (days since 1970-01-01, proleptic Gregorian), worked out
/// with integers only, so every platform gives the same answer.
/// </summary>
public static class Dates
{
    public static readonly string[] Months =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    public static readonly string[] Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    public static bool Leap(long y) => y % 4 == 0 && (y % 100 != 0 || y % 400 == 0);
    public static int DaysIn(long y, int m) => m == 2 ? (Leap(y) ? 29 : 28) : m is 4 or 6 or 9 or 11 ? 30 : 31;

    // Howard Hinnant's days_from_civil and civil_from_days.
    public static long Day(long y, int m, int d)
    {
        y -= m <= 2 ? 1 : 0;
        long era = (y >= 0 ? y : y - 399) / 400;
        long yoe = y - era * 400;
        long doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
        long doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    public static (long Y, int M, int D) Civil(long z)
    {
        z += 719468;
        long era = (z >= 0 ? z : z - 146096) / 146097;
        long doe = z - era * 146097;
        long yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        long doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        long mp = (5 * doy + 2) / 153;
        int d = (int)(doy - (153 * mp + 2) / 5 + 1);
        int m = (int)(mp < 10 ? mp + 3 : mp - 9);
        return (yoe + era * 400 + (m <= 2 ? 1 : 0), m, d);
    }

    /// <summary>1 Monday … 7 Sunday.</summary>
    public static int Weekday(long day) => (int)(((day % 7 + 7) % 7 + 3) % 7) + 1;

    /// <summary>A day number as ISO text; a year outside 1 to 9999 is an error.</summary>
    public static string Iso(string fn, long day)
    {
        var (y, m, d) = Civil(day);
        if (y < 1 || y > 9999) throw new DocError($"{fn}(): the date falls in the year {y}; dates go from 0001-01-01 to 9999-12-31");
        return $"{y:D4}-{m:D2}-{d:D2}";
    }

    /// <summary>ISO text as a day number, or an error saying what is wrong with it.</summary>
    public static long Parse(string fn, object? v)
    {
        if (v is not string s)
            throw new DocError($"{fn}(): {(v is null ? "null" : Str(v))} is not a date; a date is text, \"YYYY-MM-DD\"");
        if (s.Length != 10 || s[4] != '-' || s[7] != '-' || !s.Where((c, i) => i is not (4 or 7)).All(char.IsAsciiDigit))
            throw new DocError($"{fn}(): '{s}' is not a date; write it \"YYYY-MM-DD\", as \"2026-11-16\"");
        int y = int.Parse(s[..4], CultureInfo.InvariantCulture), m = int.Parse(s[5..7], CultureInfo.InvariantCulture), d = int.Parse(s[8..], CultureInfo.InvariantCulture);
        if (y < 1) throw new DocError($"{fn}(): '{s}' is not a date: there is no year 0");
        if (m is < 1 or > 12) throw new DocError($"{fn}(): '{s}' is not a date: there is no month {m}");
        if (d < 1 || d > DaysIn(y, m))
            throw new DocError($"{fn}(): '{s}' is not a date: {Months[m - 1]} {y} has {DaysIn(y, m)} days");
        return Day(y, m, d);
    }

    public static long Whole(string fn, string what, object? v)
    {
        double x = Num(v);
        if (double.IsNaN(x) || double.IsInfinity(x) || x != Math.Floor(x) || Math.Abs(x) > 1e9)
            throw new DocError($"{fn}(): {what} must be a whole number, not {Str(v)}");
        return (long)x;
    }

    /// <summary>date(y, m, d), a month or day past the end carried over: date(2026, 13, 1) is 2027-01-01.</summary>
    public static string Make(object? y, object? m, object? d)
    {
        long months = Whole("date", "the year", y) * 12 + Whole("date", "the month", m) - 1;
        long yy = (long)Math.Floor(months / 12.0);
        int mm = (int)(months - yy * 12) + 1;
        return Iso("date", Day(yy, mm, 1) + Whole("date", "the day", d) - 1);
    }

    /// <summary>n months on, the day kept if the month has it, else its last day.</summary>
    public static string AddMonths(object? iso, object? n)
    {
        var (y, m, d) = Civil(Parse("addMonths", iso));
        long months = y * 12 + m - 1 + Whole("addMonths", "the number of months", n);
        long yy = (long)Math.Floor(months / 12.0);
        int mm = (int)(months - yy * 12) + 1;
        if (yy < 1 || yy > 9999) throw new DocError($"addMonths(): the date falls in the year {yy}; dates go from 0001-01-01 to 9999-12-31");
        return Iso("addMonths", Day(yy, mm, Math.Min(d, DaysIn(yy, mm))));
    }

    public static Dictionary<string, object?> Parts(object? iso)
    {
        long day = Parse("dateParts", iso);
        var (y, m, d) = Civil(day);
        return new()
        {
            ["year"] = (double)y, ["month"] = (double)m, ["day"] = (double)d,
            ["weekday"] = (double)Weekday(day), ["yearDay"] = (double)(day - Day(y, 1, 1) + 1),
        };
    }

    private static readonly string[] Tokens = ["YYYY", "MMMM", "dddd", "MMM", "ddd", "YY", "MM", "DD", "M", "D"];

    /// <summary>
    /// The date written to a pattern: YYYY YY MMMM MMM MM M DD D dddd ddd; anything else is
    /// kept, and text in [brackets] is kept as it is, brackets dropped.
    /// </summary>
    public static string Format(object? iso, string pattern)
    {
        long day = Parse("fmtDate", iso);
        var (y, m, d) = Civil(day);
        var sb = new StringBuilder();
        for (int i = 0; i < pattern.Length;)
        {
            if (pattern[i] == '[')
            {
                int close = pattern.IndexOf(']', i + 1);
                if (close < 0) close = pattern.Length;
                sb.Append(pattern, i + 1, close - i - 1);
                i = close + 1;
                continue;
            }
            string? tok = Tokens.FirstOrDefault(t => string.CompareOrdinal(pattern, i, t, 0, t.Length) == 0);
            if (tok is null) { sb.Append(pattern[i++]); continue; }
            sb.Append(tok switch
            {
                "YYYY" => y.ToString("D4", CultureInfo.InvariantCulture),
                "YY" => (y % 100).ToString("D2", CultureInfo.InvariantCulture),
                "MMMM" => Months[m - 1],
                "MMM" => Months[m - 1][..3],
                "MM" => m.ToString("D2", CultureInfo.InvariantCulture),
                "M" => m.ToString(CultureInfo.InvariantCulture),
                "DD" => d.ToString("D2", CultureInfo.InvariantCulture),
                "D" => d.ToString(CultureInfo.InvariantCulture),
                "dddd" => Weekdays[Weekday(day) - 1],
                _ => Weekdays[Weekday(day) - 1][..3],
            });
            i += tok.Length;
        }
        return sb.ToString();
    }

    /// <summary>
    /// The date n working days after start (before, for n below 0): Saturdays, Sundays and
    /// the dates in skip are passed over. Each day walked costs a step.
    /// </summary>
    public static string Workdays(object? start, object? n, object? skip, Budget budget)
    {
        long day = Parse("workdays", start);
        long left = Whole("workdays", "the number of days", n);
        var skipped = new HashSet<long>();
        if (skip is List<object?> xs)
        {
            budget.Size(xs.Count);
            foreach (var x in xs) skipped.Add(Parse("workdays", x));
        }
        else if (skip is not null) throw new DocError("workdays(): skip: is a list of dates, \"YYYY-MM-DD\"");
        int dir = left < 0 ? -1 : 1;
        for (left = Math.Abs(left); left > 0;)
        {
            budget.Steps(1);
            day += dir;
            if (Weekday(day) <= 5 && !skipped.Contains(day)) left--;
        }
        return Iso("workdays", day);
    }
}

/// <summary>
/// Randomness that is the same every frame and on every platform: a number from a seed (and
/// an index), by splitmix64 on integers only.
/// </summary>
public static class Seeded
{
    private static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    // A number by its bits (a whole number as itself), text by FNV-1a over its UTF-8.
    private static ulong Key(string fn, object? v)
    {
        switch (v)
        {
            case double d when double.IsNaN(d) || double.IsInfinity(d):
                throw new DocError($"{fn}(): the seed must be a number or text, not {Str(v)}");
            case double d when d == Math.Floor(d) && Math.Abs(d) < 9e18:
                return (ulong)(long)d;
            case double d:
                return (ulong)BitConverter.DoubleToInt64Bits(d);
            case string s:
                ulong h = 0xCBF29CE484222325UL;
                foreach (byte b in Encoding.UTF8.GetBytes(s)) h = (h ^ b) * 0x100000001B3UL;
                return h;
            case bool b:
                return b ? 1UL : 0UL;
        }
        throw new DocError($"{fn}(): the seed must be a number or text, not {(v is null ? "null" : Str(v))}");
    }

    /// <summary>A number in [0, 1): the i-th of the seed's.</summary>
    public static double Random(string fn, object? seed, object? i)
    {
        ulong z = Mix(Key(fn, seed) ^ Mix(i is null ? 0UL : Key(fn, i)));
        return (z >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>
    /// The first n of the list shuffled (Fisher-Yates from the front, the k-th swap drawn by
    /// random(seed, k)), so sample(xs, n, seed) is shuffle(xs, seed).slice(0, n).
    /// </summary>
    public static List<object?> Shuffle(string fn, object? list, object? n, object? seed, Budget budget)
    {
        if (list is not List<object?> xs) throw new DocError($"{fn}(): the first argument is a list, not {(list is null ? "null" : Str(list))}");
        int count = n is null ? xs.Count : (int)Math.Clamp(Dates.Whole(fn, "the number to take", n), 0, xs.Count);
        Key(fn, seed);
        budget.Size(xs.Count);
        budget.Steps(count);
        var output = new List<object?>(xs);
        for (int k = 0; k < count && k < xs.Count - 1; k++)
        {
            int j = k + (int)(Random(fn, seed, (double)k) * (xs.Count - k));
            (output[k], output[j]) = (output[j], output[k]);
        }
        if (count < output.Count) output.RemoveRange(count, output.Count - count);
        return output;
    }
}

/// <summary>range(n), range(a, b, step?): the numbers from a up to (not including) b.</summary>
public static class Ranges
{
    public static List<object?> Range(IReadOnlyList<object?> a, Budget budget)
    {
        double from = a.Count > 1 ? Num(a[0]) : 0, to = Num(a.Count > 1 ? a[1] : a.ElementAtOrDefault(0)), step = a.Count > 2 ? Num(a[2]) : 1;
        if (a.Count == 0) throw new DocError("range() takes a count, range(5), or a start and an end, range(1, 6)");
        if (!double.IsFinite(from) || !double.IsFinite(to) || !double.IsFinite(step))
            throw new DocError($"range(): the start, end and step must be numbers, not {string.Join(", ", a.Select(Str))}");
        if (step == 0) throw new DocError("range(): the step cannot be 0");
        double span = Math.Ceiling((to - from) / step);
        long n = span > 0 ? (long)Math.Min(span, long.MaxValue / 2) : 0;
        budget.Size(n);
        budget.Steps((int)n);
        var list = new List<object?>((int)n);
        for (long i = 0; i < n; i++) list.Add(from + i * step);
        return list;
    }
}

/// <summary>Colours as hex text, "#rrggbb": built, read, mixed and checked for contrast (WCAG 2).</summary>
public static class Colours
{
    /// <summary>#rgb or #rrggbb as channels 0-255, or null.</summary>
    public static (int R, int G, int B)? Read(object? v)
    {
        if (v is not string s || s.Length is not (4 or 7) || s[0] != '#' || !s.Skip(1).All(char.IsAsciiHexDigit)) return null;
        int H(int i, int len) => int.Parse(len == 1 ? new string(s[i], 2) : s.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return s.Length == 4 ? (H(1, 1), H(2, 1), H(3, 1)) : (H(1, 2), H(3, 2), H(5, 2));
    }

    public static (int R, int G, int B) Need(string fn, object? v) =>
        Read(v) ?? throw new DocError($"{fn}(): {(v is string s ? $"'{s}'" : v is null ? "null" : Str(v))} is not a colour; write \"#rrggbb\" or \"#rgb\"{(v is string ? " (a role such as accent has no hex here)" : "")}");

    private static int Byte(double x) => (int)Math.Clamp(Math.Round(x, MidpointRounding.AwayFromZero), 0, 255);

    public static string Hex(double r, double g, double b) => $"#{Byte(r):x2}{Byte(g):x2}{Byte(b):x2}";

    /// <summary>Hue in degrees, saturation and lightness in percent.</summary>
    public static string FromHsl(double h, double s, double l)
    {
        if (!double.IsFinite(h) || double.IsNaN(s) || double.IsNaN(l)) throw new DocError("hsl(): hue, saturation and lightness must be numbers");
        h = (h % 360 + 360) % 360;
        s = Math.Clamp(s, 0, 100) / 100;
        l = Math.Clamp(l, 0, 100) / 100;
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        var (r, g, b) = (int)(h / 60) switch
        {
            0 => (c, x, 0.0), 1 => (x, c, 0.0), 2 => (0.0, c, x),
            3 => (0.0, x, c), 4 => (x, 0.0, c), _ => (c, 0.0, x),
        };
        return Hex((r + m) * 255, (g + m) * 255, (b + m) * 255);
    }

    public static (double H, double S, double L) ToHsl((int R, int G, int B) c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d == 0) return (0, 0, l * 100);
        double s = d / (1 - Math.Abs(2 * l - 1));
        double h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        h *= 60;
        if (h < 0) h += 360;
        return (h, s * 100, l * 100);
    }

    public static Dictionary<string, object?>? Of(object? v)
    {
        if (Read(v) is not { } c) return null;
        var (h, s, l) = ToHsl(c);
        return new()
        {
            ["r"] = (double)c.R, ["g"] = (double)c.G, ["b"] = (double)c.B,
            ["h"] = h, ["s"] = s, ["l"] = l, ["hex"] = Hex(c.R, c.G, c.B),
        };
    }

    public static string Mix(object? a, object? b, object? t)
    {
        var x = Need("mix", a);
        var y = Need("mix", b);
        double k = Math.Clamp(Num(t ?? 0.5), 0, 1);
        return Hex(x.R + (y.R - x.R) * k, x.G + (y.G - x.G) * k, x.B + (y.B - x.B) * k);
    }

    public static string Lighten(string fn, object? c, object? amount, int sign)
    {
        var (h, s, l) = ToHsl(Need(fn, c));
        return FromHsl(h, s, l + sign * Num(amount ?? 10));
    }

    /// <summary>WCAG 2 relative luminance, 0 (black) to 1 (white).</summary>
    public static double Luminance((int R, int G, int B) c)
    {
        static double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    /// <summary>WCAG 2 contrast ratio, 1 to 21.</summary>
    public static double Contrast((int R, int G, int B) a, (int R, int G, int B) b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    public static string Readable(object? bg)
    {
        var c = Need("readable", bg);
        return Contrast(c, (0, 0, 0)) >= Contrast(c, (255, 255, 255)) ? "#000000" : "#ffffff";
    }
}
