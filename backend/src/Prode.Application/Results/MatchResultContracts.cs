namespace Prode.Application.Results;

// Contratos de entrada de la carga de resultados reales.
// Los goles son los del final del tiempo reglamentario más la prórroga; los penales no se cargan.
// Los campos son anulables para poder validar cuerpos incompletos y responder con mensajes claros.
public sealed record SetMatchResultRequest(int? HomeGoals, int? AwayGoals);
