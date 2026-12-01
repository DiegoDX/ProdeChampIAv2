using System.Security.Cryptography;
using Prode.Application.Leagues;

namespace Prode.Infrastructure.Leagues;

// Generador aleatorio de códigos de invitación. Usa un generador criptográfico
// para que los códigos no se puedan predecir a partir de otros.
public sealed class InviteCodeGenerator : IInviteCodeGenerator
{
    public const int Length = 8;

    // Mayúsculas y dígitos sin los caracteres ambiguos 0, O, 1, I y L.
    private const string AllowedCharacters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public string Generate() => new(RandomNumberGenerator.GetItems<char>(AllowedCharacters, Length));
}
