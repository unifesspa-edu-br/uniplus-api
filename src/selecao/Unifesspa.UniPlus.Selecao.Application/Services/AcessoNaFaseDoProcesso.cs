namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AcessoNaFaseDoProcesso(
    IVerificadorDeAcesso verificador, IUnidadeDaFaseNaVersaoVigente fases, ProjetorDeItens projetor) : IAcessoNaFaseDoProcesso
{
    public async Task<AcessoNaFase> ExigirAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default)
    {
        ResultadoDoAcesso resultado = await AcessoAoProcesso
            .ExigirNaFaseAsync(verificador, fases, processoSeletivoId, faseId, permissao, cancellationToken)
            .ConfigureAwait(false);

        return Acesso(resultado);
    }

    public async Task<AcessoNaFase> ExigirSemEntregarDadoAsync(
        PermissionRequirement permissao, Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken = default)
    {
        UnidadeDaFase? fase = await fases.DaFaseAsync(processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);

        return Acesso(fase is null
            ? ResultadoDoAcesso.Negado
            : await ExigirRegistrandoSoARecusaAsync(
                    permissao, AcessoAoProcesso.ResourceDaFase(fase, processoSeletivoId), cancellationToken)
                .ConfigureAwait(false));
    }

    public async Task<DecisoesDaProjecao> DecidirClassesAsync(
        IPortaDePermissaoPorPar porta,
        IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classificacao)> pares,
        Guid processoSeletivoId,
        Guid faseId,
        CancellationToken cancellationToken = default)
    {
        UnidadeDaFase? fase = await fases.DaFaseAsync(processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);

        return fase is null
            ? DecisoesDaProjecao.Vazia
            : await projetor
                .DecidirAsync(
                    porta, AcessoAoProcesso.ResourceDaInscricao(fase.UnidadeId, processoSeletivoId, inscricaoId: null), pares,
                    cancellationToken)
                .ConfigureAwait(false);
    }

    public async Task<AcessoNaFase> RegistrarInscricoesExibidasAsync(
        PermissionRequirement permissao,
        Guid processoSeletivoId,
        Guid faseId,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default)
    {
        UnidadeDaFase? fase = await fases.DaFaseAsync(processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);

        return fase is null
            ? Acesso(ResultadoDoAcesso.Negado)
            : await RegistrarNaUnidadeAsync(
                    permissao,
                    AcessoAoProcesso.ResourceDaInscricao(fase.UnidadeId, processoSeletivoId, inscricaoId: null),
                    inscricaoIds,
                    cancellationToken)
                .ConfigureAwait(false);
    }

    private async Task<ResultadoDoAcesso> ExigirRegistrandoSoARecusaAsync(
        PermissionRequirement permissao, ResourceContext resource, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(permissao, resource, cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return decisao.Resultado;
    }

    private async Task<AcessoNaFase> RegistrarNaUnidadeAsync(
        PermissionRequirement permissao, ResourceContext inscricoesDoProcesso, IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador
            .AvaliarAsync(permissao, inscricoesDoProcesso, cancellationToken)
            .ConfigureAwait(false);
        await RegistrarDecisaoAsync(decisao, inscricaoIds, cancellationToken).ConfigureAwait(false);

        return Acesso(decisao.Resultado);
    }

    // A decisão é uma só, sobre o processo: a permitida gera um registro por inscrição exibida (ADR-0153); a negada, o
    // registro da recusa.
    private Task RegistrarDecisaoAsync(
        DecisaoDeAcesso decisao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        decisao is DecisaoPermitida permitida
            ? verificador.RegistrarParaCadaAsync(
                permitida, ResourceTiposSelecao.Inscricao, inscricaoIds, resourceEhInscricao: true, cancellationToken)
            : verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken);

    private static AcessoNaFase Acesso(ResultadoDoAcesso resultado) => new(resultado, resultado == ResultadoDoAcesso.Permitido
        ? null
        : AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, AcessoAoProcesso.NaoEncontrado()));
}
