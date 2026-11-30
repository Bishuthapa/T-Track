using FluentAssertions;
using TTrack.NepaliCalendar;

namespace TTrack.API.Tests.Unit;

public sealed class BikramSambatTests
{
    [Theory]
    [InlineData(2082, 1, 1, "2025-04-14")] // Nepali New Year 2082
    [InlineData(2081, 1, 1, "2024-04-13")] // Nepali New Year 2081
    [InlineData(2000, 1, 1, "1943-04-13")] // table anchor
    public void Known_new_year_dates_convert_both_ways(int y, int m, int d, string ad)
    {
        var adDate = DateOnly.Parse(ad);
        BikramSambat.ToAd(new BsDate(y, m, d)).Should().Be(adDate);
        BikramSambat.ToBs(adDate).Should().Be(new BsDate(y, m, d));
    }

    [Fact]
    public void Every_day_in_the_table_round_trips()
    {
        for (var ad = BikramSambat.MinAdDate; ad <= BikramSambat.MaxAdDate; ad = ad.AddDays(1))
            BikramSambat.ToAd(BikramSambat.ToBs(ad)).Should().Be(ad);
    }

    [Fact]
    public void Consecutive_ad_days_are_consecutive_bs_days()
    {
        var previous = BikramSambat.ToBs(BikramSambat.MinAdDate);
        for (var ad = BikramSambat.MinAdDate.AddDays(1); ad <= BikramSambat.MaxAdDate; ad = ad.AddDays(1))
        {
            var bs = BikramSambat.ToBs(ad);
            var expected = previous.Day < BikramSambat.DaysInMonth(previous.Year, previous.Month)
                ? previous with { Day = previous.Day + 1 }
                : previous.Month < 12 ? new BsDate(previous.Year, previous.Month + 1, 1) : new BsDate(previous.Year + 1, 1, 1);
            bs.Should().Be(expected);
            previous = bs;
        }
    }

    [Fact]
    public void A_bs_month_range_covers_exactly_its_days()
    {
        var (first, last) = BikramSambat.MonthRange(2083, 8); // Mangsir 2083
        (last.DayNumber - first.DayNumber + 1).Should().Be(BikramSambat.DaysInMonth(2083, 8));
        BikramSambat.ToBs(first).Should().Be(new BsDate(2083, 8, 1));
        BikramSambat.ToBs(first.AddDays(-1)).Month.Should().Be(7);
        BikramSambat.ToBs(last.AddDays(1)).Should().Be(new BsDate(2083, 9, 1));
    }

    [Fact]
    public void Dates_outside_the_table_throw_instead_of_guessing()
    {
        FluentActions.Invoking(() => BikramSambat.ToBs(BikramSambat.MinAdDate.AddDays(-1))).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => BikramSambat.ToBs(BikramSambat.MaxAdDate.AddDays(1))).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => BikramSambat.ToAd(new BsDate(2082, 1, 33))).Should().Throw<ArgumentOutOfRangeException>();
        BikramSambat.TryToBs(new DateOnly(1900, 1, 1), out _).Should().BeFalse();
    }

    [Fact]
    public void Frontend_copy_of_the_calendar_table_matches_the_source()
    {
        var root = RepoRoot();
        var source = Path.Combine(root, "TTrack.NepaliCalendar", "Data", "bs-calendar.json");
        var frontend = Path.Combine(root, "TTrack.Frontend", "src", "utils", "bs-calendar.json");
        if (!File.Exists(frontend)) return; // frontend not checked out (backend-only CI job is still covered by the frontend's own drift test)

        Normalize(File.ReadAllText(frontend)).Should().Be(Normalize(File.ReadAllText(source)),
            "run `npm run sync:bs-calendar` in TTrack.Frontend after editing the table");
    }

    private static string Normalize(string json) => string.Concat(json.Where(c => !char.IsWhiteSpace(c)));

    /// <summary>Found from this source file's own path, so it works wherever the build output lands (--artifacts-path, CI).</summary>
    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TTrack.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root (TTrack.slnx) not found.");
    }
}
