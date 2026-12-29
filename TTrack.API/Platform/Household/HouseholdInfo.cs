using Microsoft.EntityFrameworkCore;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Time;

namespace TTrack.API.Platform.Household;

public sealed class HouseholdInfo(AppDbContext db, IClock clock) : IHouseholdInfo
{
    private HouseholdFacts? _facts;

    public async Task<HouseholdFacts> GetAsync(CancellationToken ct)
    {
        if (_facts is not null) return _facts;
        var s = await db.HouseholdSettings.AsNoTracking().Select(x => new { x.HomeCurrency, x.TimeZone }).SingleAsync(ct);
        return _facts = new HouseholdFacts(s.HomeCurrency, clock.Today(s.TimeZone));
    }
}
