namespace StockFlow.Application;

public enum FailureKind { Invalid, Missing, Conflict, Unauthenticated }

public sealed record Failure(FailureKind Kind, string? Detail);

public sealed record Outcome<T>
{
    private Outcome(T? value, Failure? error) { Value = value; Error = error; }

    public T? Value { get; }
    public Failure? Error { get; }

    public static Outcome<T> Success(T value) => new(value, null);
    public static Outcome<T> Invalid(string detail) => new(default, new(FailureKind.Invalid, detail));
    public static Outcome<T> Missing(string? detail = null) => new(default, new(FailureKind.Missing, detail));
    public static Outcome<T> Conflict(string detail) => new(default, new(FailureKind.Conflict, detail));
    public static Outcome<T> Unauthenticated() => new(default, new(FailureKind.Unauthenticated, null));
}
