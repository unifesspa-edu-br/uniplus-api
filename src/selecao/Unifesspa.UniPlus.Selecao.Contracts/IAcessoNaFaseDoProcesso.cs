namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Decide, para outro módulo, uma permissão que vale na unidade que conduz a fase do processo (ADR-0159).</summary>
public interface IAcessoNaFaseDoProcesso
{
    Task<AcessoNaFase> ExigirAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decide como <see cref="ExigirAsync"/>, mas só a recusa fica no registro de acessos: serve ao ato que exige de quem o
    /// pratica poder ver um dado e não o entrega, e por isso não teve acesso a registrar.
    /// </summary>
    Task<AcessoNaFase> ExigirSemEntregarDadoAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decide, sem registrar, que classes de dado das inscrições a pessoa pode ver na unidade da fase, pela permissão que a
    /// porta de quem chama dá a cada par. Numa fase que não existe, nenhuma.
    /// </summary>
    Task<DecisoesDaProjecao> DecidirClassesAsync(
        IPortaDePermissaoPorPar porta,
        IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> pares,
        Guid processoSeletivoId,
        Guid faseId,
        CancellationToken cancellationToken = default);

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
