using FluentAssertions;
using TTrack.API.Modules.Budgets.Services;
using TTrack.API.Platform.Household.Entities;
using TTrack.NepaliCalendar;

namespace TTrack.API.Tests.Unit;

public sealed class BudgetPeriodTests
{
    private static BudgetPeriod Of(string date, BudgetMonthMode mode = BudgetMonthMode.AdMonth, int? day = null) =>
        BudgetPeriod.Containing(DateOnly.Parse(date), mode, day);

    private static BudgetPeriod Period(string from, string to) => new(DateOnly.Parse(from), DateOnly.Parse(to));

    [Fact]
    public void A_calendar_month_runs_first_to_last() => Of("2028-02-10").Should().Be(Period("2028-02-01", "2028-02-29"));

    [Fact]
    public void A_salary_day_month_crosses_the_calendar_month_and_February()
    {
        Of("2027-02-10", BudgetMonthMode.FromDay, 25).Should().Be(Period("2027-01-25", "2027-02-24"));
        Of("2027-02-25", BudgetMonthMode.FromDay, 25).Should().Be(Period("2027-02-25", "2027-03-24"));
        Of("2027-01-03", BudgetMonthMode.FromDay, 25).Should().Be(Period("2026-12-25", "2027-01-24"));
    }

    [Fact]
    public void The_first_accepted_month_still_has_one_before_it() =>
        Of("2000-01-15").Previous(BudgetMonthMode.AdMonth, null).Should().Be(Period("1999-12-01", "1999-12-31"));

    [Fact]
    public void A_BS_month_is_the_whole_Nepali_month_and_the_one_before_ends_the_day_before()
    {
        var period = Of("2026-12-31", BudgetMonthMode.BsMonth);
        var bs = BikramSambat.ToBs(period.From);

        bs.Day.Should().Be(1);
        (period.From, period.To).Should().Be(BikramSambat.MonthRange(bs.Year, bs.Month));
        period.Previous(BudgetMonthMode.BsMonth, null).To.Should().Be(period.From.AddDays(-1));
    }
}
