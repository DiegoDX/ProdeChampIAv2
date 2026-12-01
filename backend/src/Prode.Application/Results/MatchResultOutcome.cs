namespace Prode.Application.Results;

public enum MatchResultError
{
    None,
    Validation,
    NotFound,
    Conflict
}

// Resultado del caso de uso de carga de resultados. La Api lo traduce al código HTTP correspondiente.
public sealed class MatchResultOutcome<T>
{
    internal MatchResultOutcome(T? value, MatchResultError error, string? message, IReadOnlyDictionary<string, string[]>? validationErrors)
    {
        Value = value;
        Error = error;
        Message = message;
        ValidationErrors = validationErrors ?? new Dictionary<string, string[]>();
    }

    public T? Value { get; }
    public MatchResultError Error { get; }
    public string? Message { get; }
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }
    public bool Succeeded => Error == MatchResultError.None;
}

// Fábricas de MatchResultOutcome<T>. Viven en una clase no genérica para no declarar
// miembros estáticos en un tipo genérico (CA1000) y para que el compilador infiera T.
public static class MatchResultOutcome
{
    public static MatchResultOutcome<T> Success<T>(T value) => new(value, MatchResultError.None, null, null);

    public static MatchResultOutcome<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors, string message = MatchResultMessages.ValidationFailed) =>
        new(default, MatchResultError.Validation, message, errors);

    public static MatchResultOutcome<T> NotFound<T>(string message) => new(default, MatchResultError.NotFound, message, null);

    public static MatchResultOutcome<T> Conflict<T>(string message) => new(default, MatchResultError.Conflict, message, null);
}
