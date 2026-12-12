namespace TaskDash.Application.Common;

/// <summary>
/// Non-generic operation result. Prefer this over exceptions for validation / business failures.
/// </summary>
public class Result
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static Result Ok() => new() { Succeeded = true };

    public static Result Fail(string error) =>
        new() { Succeeded = false, Error = error, Errors = new[] { error } };

    public static Result Fail(IEnumerable<string> errors)
    {
        var list = errors.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        return new Result
        {
            Succeeded = false,
            Error = list.FirstOrDefault(),
            Errors = list
        };
    }
}

/// <summary>
/// Operation result with a value on success.
/// </summary>
public class Result<T> : Result
{
    public T? Value { get; init; }

    public static Result<T> Ok(T value) =>
        new() { Succeeded = true, Value = value };

    public new static Result<T> Fail(string error) =>
        new() { Succeeded = false, Error = error, Errors = new[] { error } };

    public new static Result<T> Fail(IEnumerable<string> errors)
    {
        var list = errors.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        return new Result<T>
        {
            Succeeded = false,
            Error = list.FirstOrDefault(),
            Errors = list
        };
    }
}
