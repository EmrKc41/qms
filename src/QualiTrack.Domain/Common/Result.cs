namespace QualiTrack.Domain.Common;

public readonly record struct Result<T>(bool Success, T? Value, string? Error)
{
    public static Result<T> Ok(T value)         => new(true,  value,  null);
    public static Result<T> Fail(string error)  => new(false, default, error);
}
