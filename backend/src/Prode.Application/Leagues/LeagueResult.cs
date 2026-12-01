namespace Prode.Application.Leagues;

public enum LeagueError
{
    None,
    Validation,
    NotFound,
    Conflict
}

// Resultado de un caso de uso de ligas. La Api lo traduce al código HTTP correspondiente.
// STUB (issue #7): solo la forma del contrato; las fábricas se agregan al implementar.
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
