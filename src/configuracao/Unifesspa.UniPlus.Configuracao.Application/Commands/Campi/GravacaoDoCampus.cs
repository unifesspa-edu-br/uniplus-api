namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Ponto comum da gravação do campus. A consulta prévia e a violação do índice da sigla
/// no banco devolvem exatamente a mesma recusa, apontando o campo <c>sigla</c>.
/// </summary>
internal static class GravacaoDoCampus
{
    public static FieldError SiglaJaExiste() =>
        new("sigla", new DomainError(
            CampusErrorCodes.SiglaJaExiste,
            "Já existe um campus vivo com a sigla informada."));

    /// <summary>
    /// Grava e devolve a recusa de sigla já existente quando outra gravação simultânea
    /// ocupou a sigla entre a consulta e o commit; descarta o que ficou pendente para que
    /// a gravação não seja repetida. Qualquer outra falha propaga.
    /// </summary>
    public static async Task<FieldError?> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception excecao) when (UniqueConstraintViolation.RecusaDoIndiceViolado(excecao) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return recusa;
        }
    }
}
