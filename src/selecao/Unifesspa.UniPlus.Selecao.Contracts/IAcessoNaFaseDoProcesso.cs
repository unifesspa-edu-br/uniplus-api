namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Decide, para outro módulo, uma permissão que vale na unidade que conduz a fase do processo (ADR-0159).</summary>
public interface IAcessoNaFaseDoProcesso
{
    Task<AcessoNaFase> ExigirAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra o acesso a cada inscrição que a unidade da fase está para ver, pela permissão que a libera. Quem chama só
    /// entrega o dado quando o resultado permite; o registro que não se grava lança, e nada se entrega.
    /// </summary>
    Task<AcessoNaFase> RegistrarInscricoesExibidasAsync(
        PermissionRequirement permissao,
        Guid processoSeletivoId,
        Guid faseId,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default);
}
