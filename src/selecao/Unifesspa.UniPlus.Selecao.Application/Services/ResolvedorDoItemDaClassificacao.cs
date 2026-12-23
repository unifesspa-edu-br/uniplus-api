namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>O item do edital em que o acesso à classificação é decidido.</summary>
/// <param name="ProdutoId">O item, na versão dada.</param>
/// <param name="VersaoConfiguracaoId">A versão publicada em que o item e a unidade foram lidos: quem atende o pedido usa a mesma.</param>
/// <param name="Fase">A fase do item, ou da etapa dele, e a unidade que a conduz.</param>
public sealed record ItemDaClassificacao(Guid ProdutoId, Guid VersaoConfiguracaoId, UnidadeDaFase Fase);

/// <summary>
/// Acha, na versão publicada vigente, a fase do item do edital e a unidade responsável por ela. É o único lugar que diz qual
/// unidade calcula e consulta a classificação.
/// </summary>
public sealed class ResolvedorDoItemDaClassificacao(ConfiguracaoVigenteDoProcesso configuracoes, TimeProvider relogio)
{
    /// <returns>O item, ou nulo quando ele, a fase ou a unidade não existem na versão vigente.</returns>
    public async Task<ItemDaClassificacao?> ResolverAsync(Guid processoSeletivoId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(processoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return lida is { IsSuccess: true, Value: { } vigente } ? Em(vigente, produtoId) : null;
    }

    /// <returns>O item na versão dada, ou nulo quando ele, a fase ou a unidade não existem nela.</returns>
    internal static ItemDaClassificacao? Em(ConfiguracaoVigente vigente, Guid produtoId) =>
        vigente.Configuracao.Cronograma.CronogramaFases.FaseDoItem(vigente.Configuracao.Avaliacao.Etapas, produtoId)
            is { UnidadeResponsavel.OrigemId: { } unidade } fase
            ? new(produtoId, vigente.VersaoConfiguracaoId, new(fase.Id, unidade))
            : null;
}
