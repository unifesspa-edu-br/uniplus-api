namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A consulta prévia e a violação do índice da sigla devolvem a mesma recusa.
/// </summary>
internal static class RecusasDoCampus
{
    public static FieldError SiglaJaExiste() =>
        new("sigla", new DomainError(
            CampusErrorCodes.SiglaJaExiste,
            "Já existe um campus vivo com a sigla informada."));
}
