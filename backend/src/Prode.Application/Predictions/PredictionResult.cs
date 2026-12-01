namespace Prode.Application.Predictions;

public enum PredictionError
{
    None,
    Validation,
    NotFound,
    Conflict,
    Forbidden
}

// Resultado de un caso de uso de pronósticos. La Api lo traduce al código HTTP correspondiente.
public sealed class PredictionResult<T>
{
    internal PredictionResult(T? value, PredictionError error, string? message, IReadOnlyDictionary<string, string[]>? validationErrors)
    {
        Value = value;
        Error = error;
        Message = message;
        ValidationErrors = validationErrors ?? new Dictionary<string, string[]>();
    }

    public T? Value { get; }
    public PredictionError Error { get; }
    public string? Message { get; }
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }
    public bool Succeeded => Error == PredictionError.None;
}

// Fábricas de PredictionResult<T>. Viven en una clase no genérica para no declarar
// miembros estáticos en un tipo genérico (CA1000) y para que el compilador infiera T.
public static class PredictionResult
{
    public static PredictionResult<T> Success<T>(T value) => new(value, PredictionError.None, null, null);

    public static PredictionResult<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors, string message = PredictionMessages.ValidationFailed) =>
        new(default, PredictionError.Validation, message, errors);

    public static PredictionResult<T> NotFound<T>(string message) => new(default, PredictionError.NotFound, message, null);

    public static PredictionResult<T> Conflict<T>(string message) => new(default, PredictionError.Conflict, message, null);

    public static PredictionResult<T> Forbidden<T>(string message) => new(default, PredictionError.Forbidden, message, null);
}
