namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A recusa do nome já usado por outra modalidade viva, igual para cadastrar e atualizar. A conferência roda
/// quando o nome foi aceito, mesmo que outro campo tenha sido recusado.
/// </summary>
internal static class ConflitosDaModalidade
{
    private const string CampoDoNome = "nome";

    /// <param name="excluirId">A modalidade que está sendo atualizada, para manter o próprio nome; nulo no cadastro.</param>
    public static async Task<FieldError?> RecusaDoNomeAsync(
        string? nome, IReadOnlyList<FieldError> recusasDeCampo, Guid? excluirId, IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(nome) || recusasDeCampo.Any(static recusa => recusa.Field == CampoDoNome))
        {
            return null;
        }

        return await repository.NomeExisteEntreVivosAsync(nome.Trim(), excluirId, cancellationToken).ConfigureAwait(false)
            ? new FieldError(CampoDoNome, UniqueConstraintViolation.NomeJaExisteErro())
            : null;
    }
}
