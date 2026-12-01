namespace Prode.Application.Leagues;

public enum LeagueError
{
    None,
    Validation,
    NotFound,
    Conflict
}

// Resultado de un caso de uso de ligas. La Api lo traduce al código HTTP correspondiente.
public sealed class LeagueResult<T>
{
    internal LeagueResult(T? value, LeagueError error, string? message, IReadOnlyDictionary<string, string[]>? validationErrors)
    {
        Value = value;
        Error = error;
        Message = message;
        ValidationErrors = validationErrors ?? new Dictionary<string, string[]>();
    }

    public T? Value { get; }
    public LeagueError Error { get; }
    public string? Message { get; }
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }
    public bool Succeeded => Error == LeagueError.None;
}

// Fábricas de LeagueResult<T>. Viven en una clase no genérica para no declarar
// miembros estáticos en un tipo genérico (CA1000) y para que el compilador infiera T.
public static class LeagueResult
{
    public static LeagueResult<T> Success<T>(T value) => new(value, LeagueError.None, null, null);

    public static LeagueResult<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors, string message = LeagueMessages.ValidationFailed) =>
        new(default, LeagueError.Validation, message, errors);

    public static LeagueResult<T> NotFound<T>(string message) => new(default, LeagueError.NotFound, message, null);

    public static LeagueResult<T> Conflict<T>(string message) => new(default, LeagueError.Conflict, message, null);
}
