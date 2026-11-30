namespace TTrack.API.Platform.Time;

/// <summary>The only source of "now" in the app, so tests can freeze time and SQL never calls GETDATE() (CONVENTIONS Rule 13).</summary>
public interface IClock
{
    DateTime UtcNow { get; }

    /// <summary>Today's date in the given IANA/Windows time zone (default Asia/Kathmandu) — never server local time (CONVENTIONS Rule 6).</summary>
    DateOnly Today(string timeZoneId);
}
