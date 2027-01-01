using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household.Entities;
using TTrack.NepaliCalendar;

namespace TTrack.API.Modules.Budgets.Services;

/// <summary>One budget month, first and last day included (BUDGETS D1).</summary>
public readonly record struct BudgetPeriod(DateOnly From, DateOnly To)
{
    /// <summary>The budget month <paramref name="date"/> falls in, by the household's setting.</summary>
    public static BudgetPeriod Containing(DateOnly date, BudgetMonthMode mode, int? startDay)
    {
        if (date.Year is < 2000 or > 2090) throw new AppValidationException("date", "Pick a date between 2000 and 2090.");
        return Around(date, mode, startDay);
    }

    /// <summary>No range check: the month before the first accepted one must still be found.</summary>
    private static BudgetPeriod Around(DateOnly date, BudgetMonthMode mode, int? startDay)
    {
        if (mode == BudgetMonthMode.BsMonth)
        {
            if (!BikramSambat.CanConvert(date)) throw new AppValidationException("date", "That date is outside the BS calendar.");
            var bs = BikramSambat.ToBs(date);
            var (first, last) = BikramSambat.MonthRange(bs.Year, bs.Month);
            return new(first, last);
        }
        var day = mode == BudgetMonthMode.FromDay ? startDay ?? 1 : 1;
        var from = new DateOnly(date.Year, date.Month, day);
        if (date < from) from = from.AddMonths(-1);
        return new(from, from.AddMonths(1).AddDays(-1));
    }

    public BudgetPeriod Previous(BudgetMonthMode mode, int? startDay) => Around(From.AddDays(-1), mode, startDay);
}
