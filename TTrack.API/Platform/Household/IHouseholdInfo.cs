namespace TTrack.API.Platform.Household;

/// <summary>Small household facts the money modules need on most requests.</summary>
public interface IHouseholdInfo
{
    Task<HouseholdFacts> GetAsync(CancellationToken ct);
}

/// <param name="HomeCurrency">e.g. NPR.</param>
/// <param name="Today">Today in the household's time zone — never server time (CONVENTIONS Rule 6).</param>
public sealed record HouseholdFacts(string HomeCurrency, DateOnly Today);
