namespace TTrack.API.Platform.Errors;

/// <summary>An expected failure with a user-facing message, returned as RFC 7807 ProblemDetails (CONVENTIONS Rule 8).</summary>
public abstract class AppException(int status, string title, string detail) : Exception(detail)
{
    public int Status { get; } = status;
    public string Title { get; } = title;
}

/// <summary>404. Also used when the row exists but belongs to another household or is another member's Private item — never reveal existence.</summary>
public sealed class NotFoundException(string detail = "Not found.") : AppException(404, "Not found", detail);

public sealed class ForbiddenException(string detail) : AppException(403, "Forbidden", detail);

public sealed class UnauthorizedException(string detail) : AppException(401, "Unauthorized", detail);

public sealed class ConflictException(string detail) : AppException(409, "Conflict", detail);

/// <summary>400 with field errors keyed by camelCase field name, so the frontend can show each under its input.</summary>
public sealed class AppValidationException(IDictionary<string, string[]> errors)
    : AppException(400, "Validation failed", "One or more fields are invalid.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;

    public AppValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] }) { }
}
