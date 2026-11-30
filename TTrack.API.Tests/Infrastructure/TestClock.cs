using TTrack.API.Platform.Time;

namespace TTrack.API.Tests.Infrastructure;

/// <summary>Real time plus an offset tests can push forward (e.g. to expire an invite).</summary>
public sealed class TestClock : IClock
{
    private TimeSpan _offset;

    public DateTime UtcNow => DateTime.UtcNow + _offset;

    public DateOnly Today(string timeZoneId)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var tz) ? tz : TimeZoneInfo.Utc;
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, zone));
    }

    public void Advance(TimeSpan by) => _offset += by;
    public void Reset() => _offset = TimeSpan.Zero;
}
