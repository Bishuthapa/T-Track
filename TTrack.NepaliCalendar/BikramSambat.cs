using System.Text.Json;

namespace TTrack.NepaliCalendar;

/// <summary>A Bikram Sambat date. Month is 1 (Baisakh) to 12 (Chaitra).</summary>
public readonly record struct BsDate(int Year, int Month, int Day)
{
    public override string ToString() => $"{Year:D4}-{Month:D2}-{Day:D2}";
}

/// <summary>
/// Bikram Sambat (BS) and AD conversion over the month-length table in <c>Data/bs-calendar.json</c>.
/// Conversion is a day count from a fixed anchor: BS 2000-01-01 = AD 1943-04-13.
/// Dates outside the table throw <see cref="ArgumentOutOfRangeException"/>; nothing is guessed.
/// </summary>
public static class BikramSambat
{
    /// <summary>AD date of BS 2000-01-01 (the first row of the table).</summary>
    public static readonly DateOnly Anchor = new(1943, 4, 13);

    public static readonly IReadOnlyList<string> MonthNames =
    [
        "Baisakh", "Jestha", "Asar", "Shrawan", "Bhadra", "Asoj",
        "Kartik", "Mangsir", "Poush", "Magh", "Falgun", "Chaitra",
    ];

    private static readonly SortedDictionary<int, int[]> Years = Load();

    public static int FirstYear => Years.Keys.First();
    public static int LastYear => Years.Keys.Last();

    /// <summary>First AD date the table can convert.</summary>
    public static DateOnly MinAdDate => Anchor;

    /// <summary>Last AD date the table can convert (BS last-year Chaitra, last day).</summary>
    public static DateOnly MaxAdDate => ToAd(new BsDate(LastYear, 12, DaysInMonth(LastYear, 12)));

    public static int DaysInMonth(int year, int month)
    {
        if (!Years.TryGetValue(year, out var months))
            throw new ArgumentOutOfRangeException(nameof(year), year, $"BS year must be {FirstYear}-{LastYear}.");
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), month, "BS month must be 1-12.");
        return months[month - 1];
    }

    public static bool IsValid(BsDate d) =>
        Years.TryGetValue(d.Year, out var months)
        && d.Month is >= 1 and <= 12
        && d.Day >= 1 && d.Day <= months[d.Month - 1];

    public static bool CanConvert(DateOnly ad) => ad >= MinAdDate && ad <= MaxAdDate;

    public static BsDate ToBs(DateOnly ad)
    {
        if (!CanConvert(ad))
            throw new ArgumentOutOfRangeException(nameof(ad), ad, $"AD date must be {MinAdDate:yyyy-MM-dd} to {MaxAdDate:yyyy-MM-dd}.");

        var remaining = ad.DayNumber - Anchor.DayNumber;
        foreach (var (year, months) in Years)
        {
            var yearDays = months.Sum();
            if (remaining >= yearDays) { remaining -= yearDays; continue; }

            for (var m = 0; m < 12; m++)
            {
                if (remaining < months[m]) return new BsDate(year, m + 1, remaining + 1);
                remaining -= months[m];
            }
        }
        throw new InvalidOperationException("Unreachable: date was range-checked.");
    }

    public static bool TryToBs(DateOnly ad, out BsDate bs)
    {
        if (CanConvert(ad)) { bs = ToBs(ad); return true; }
        bs = default;
        return false;
    }

    public static DateOnly ToAd(BsDate bs)
    {
        if (!IsValid(bs))
            throw new ArgumentOutOfRangeException(nameof(bs), bs, "Not a BS date the calendar table carries.");

        var days = 0;
        foreach (var (year, months) in Years)
        {
            if (year == bs.Year) break;
            days += months.Sum();
        }
        var target = Years[bs.Year];
        for (var m = 0; m < bs.Month - 1; m++) days += target[m];
        days += bs.Day - 1;
        return Anchor.AddDays(days);
    }

    /// <summary>The AD date range [first, last] covered by one BS month. Used by month filters and budgets.</summary>
    public static (DateOnly First, DateOnly Last) MonthRange(int year, int month)
    {
        var first = ToAd(new BsDate(year, month, 1));
        return (first, first.AddDays(DaysInMonth(year, month) - 1));
    }

    private static SortedDictionary<int, int[]> Load()
    {
        using var stream = typeof(BikramSambat).Assembly
            .GetManifestResourceStream("TTrack.NepaliCalendar.Data.bs-calendar.json")
            ?? throw new InvalidOperationException("Embedded bs-calendar.json missing.");
        var rows = JsonSerializer.Deserialize<int[][]>(stream)
            ?? throw new InvalidOperationException("bs-calendar.json is empty.");

        var result = new SortedDictionary<int, int[]>();
        var expectedYear = rows[0][0];
        foreach (var row in rows)
        {
            if (row.Length != 13) throw new InvalidOperationException($"bs-calendar.json row {row[0]} must have 13 numbers.");
            if (row[0] != expectedYear++) throw new InvalidOperationException($"bs-calendar.json years must be consecutive (at {row[0]}).");
            if (row.Skip(1).Any(d => d is < 29 or > 32)) throw new InvalidOperationException($"bs-calendar.json row {row[0]} has a month outside 29-32 days.");
            result[row[0]] = row[1..];
        }
        return result;
    }
}
