namespace Prode.Application.Leagues;

// Genera códigos de invitación: 8 caracteres en mayúsculas, sin caracteres ambiguos (0, O, 1, I, L).
// No garantiza unicidad; eso lo verifica el caso de uso contra el repositorio.
public interface IInviteCodeGenerator
{
    string Generate();
}
