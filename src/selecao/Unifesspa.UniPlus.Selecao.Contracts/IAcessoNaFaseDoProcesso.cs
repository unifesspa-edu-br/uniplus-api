namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Decide, para outro módulo, uma permissão que vale na unidade que conduz a fase do processo (ADR-0159).</summary>
public interface IAcessoNaFaseDoProcesso
{
    Task<AcessoNaFase> ExigirAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default);
}
