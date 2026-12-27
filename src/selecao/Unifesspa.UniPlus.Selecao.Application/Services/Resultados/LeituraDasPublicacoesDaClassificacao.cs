namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma publicação de resultado da classificação.</summary>
/// <param name="Original">A primeira publicação do resultado naquele ciclo.</param>
/// <param name="UltimoAtoId">O último ato que a corrige, ou ela mesma quando não há correção.</param>
/// <param name="Item">O item do edital publicado.</param>
/// <param name="Vigente">A versão da configuração que vigorava quando o resultado foi publicado pela primeira vez.</param>
internal sealed record PublicacaoDaClassificacao(
    AtoDoProcesso Original, Guid UltimoAtoId, ItemDaClassificacao Item, ConfiguracaoVigente Vigente);

/// <summary>Um item de resultado que decide a classificação.</summary>
/// <param name="Papel">Se o resultado é preliminar ou definitivo.</param>
/// <param name="Fase">A fase do item ou, no item de etapa, a fase em que a etapa acontece.</param>
internal sealed record ItemDaClassificacao(PapelDaPublicacaoPrevista Papel, FaseCronograma? Fase);

/// <summary>
/// Lê os resultados publicados que decidem a classificação. Quem diz se o item publicado decide é a configuração que vigorava
/// quando ele foi publicado: a retificação posterior não faz um resultado aparecer nem sumir.
/// </summary>
public sealed class LeituraDasPublicacoesDaClassificacao(IAtoDoProcessoRepository atos, ConfiguracaoVigenteDoProcesso configuracoes)
{
    /// <summary>Da publicação mais recente para a mais antiga.</summary>
    internal async Task<Result<IReadOnlyList<PublicacaoDaClassificacao>>> ListarAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
        => await ListarAsync(processoSeletivoId, await atos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    internal async Task<Result<IReadOnlyList<PublicacaoDaClassificacao>>> ListarAsync(
        Guid processoSeletivoId, IReadOnlyList<AtoDoProcesso> atosDoProcesso, CancellationToken cancellationToken)
    {
        CadeiasDosProdutosPrevistos cadeias = CadeiasDosProdutosPrevistos.De(atosDoProcesso);
        List<PublicacaoDaClassificacao> lidas = [];
        foreach (IGrouping<DateTimeOffset, AtoDoProcesso> doInstante in cadeias.PublicacoesOriginais().GroupBy(static ato => ato.PublicadoEm))
        {
            Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processoSeletivoId, doInstante.Key, cancellationToken).ConfigureAwait(false);
            if (vigente.IsFailure)
            {
                return Result<IReadOnlyList<PublicacaoDaClassificacao>>.Failure(vigente.Error!);
            }

            lidas.AddRange(DaClassificacao(doInstante, vigente.Value!, cadeias.Correcoes));
        }

        return Result<IReadOnlyList<PublicacaoDaClassificacao>>.Success(DaMaisRecente(lidas));
    }

    private static List<PublicacaoDaClassificacao> DaMaisRecente(IEnumerable<PublicacaoDaClassificacao> publicacoes) =>
    [
        .. publicacoes
            .OrderByDescending(static publicacao => publicacao.Original.PublicadoEm)
            .ThenByDescending(static publicacao => publicacao.Original.OrdemDeRegistro),
    ];

    private static IEnumerable<PublicacaoDaClassificacao> DaClassificacao(
        IEnumerable<AtoDoProcesso> originais, ConfiguracaoVigente vigente, CorrecoesDosAtosDoProcesso correcoes)
    {
        Dictionary<string, ItemDaClassificacao> itens = ItensQueDecidem(vigente.Configuracao);
        foreach (AtoDoProcesso original in originais)
        {
            string chave = original.PublicacaoComContexto?.Item.Chave ?? original.ItemDoEdital!;
            if (itens.TryGetValue(chave, out ItemDaClassificacao? item))
            {
                yield return new(original, correcoes.CadeiaDaPublicacao(original)[^1].Id, item, vigente);
            }
        }
    }

    private static Dictionary<string, ItemDaClassificacao> ItensQueDecidem(ConfiguracaoPublicada configuracao)
    {
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;

        return fases.SelectMany(ItensDaFaseQueDecidem)
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(etapa => ItensDaEtapaQueDecidem(etapa, fases)))
            .ToDictionary(static par => par.Chave, static par => par.Item, StringComparer.Ordinal);
    }

    private static IEnumerable<(string Chave, ItemDaClassificacao Item)> ItensDaFaseQueDecidem(FaseCronograma fase) =>
        fase.Produtos
            .Where(produto => PublicacaoDoResultadoDaClassificacao.Decide(fase, produto))
            .Select(produto => (IdentidadeDoItemDoEdital.DaFase(fase, produto).Chave, new ItemDaClassificacao(produto.Papel!.Value, fase)));

    private static IEnumerable<(string Chave, ItemDaClassificacao Item)> ItensDaEtapaQueDecidem(
        EtapaProcesso etapa, IReadOnlyList<FaseCronograma> fases)
    {
        FaseCronograma? fase = fases.FirstOrDefault(item => string.Equals(item.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));

        return etapa.Produtos
            .Where(produto => PublicacaoDoResultadoDaClassificacao.Decide(etapa, produto))
            .Select(produto => (IdentidadeDoItemDoEdital.DaEtapa(etapa, produto).Chave, new ItemDaClassificacao(produto.Papel!.Value, fase)));
    }
}
