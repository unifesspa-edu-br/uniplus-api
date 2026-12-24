namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Diz, para mostrar, se cada banca das análises está pronta e quem está em exercício nela. A quantidade de consultas depende só de em
/// quantos lugares (a fase e as etapas dela) as análises acontecem, e não de quantas são as bancas.
/// </summary>
public sealed class SituacaoAtualDasBancas(IComposicaoDaBancaRepository composicoes, IDesignacoesDeQuemAvaliaRepository designacoes)
{
    /// <summary>A banca que o processo não tem mais não está pronta e vem sem ninguém.</summary>
    internal async Task<IReadOnlyDictionary<Guid, SituacaoDaBancaAgora>> LerAsync(Guid processoId, Guid faseId,
        IReadOnlyCollection<AnaliseComBancas> analises, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<DesignacaoNaBanca> emExercicio = await designacoes.ListarEmExercicioAsync(
            Ids(analises.SelectMany(static analise => analise.Bancas)), instante, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SituacaoDaBancaAgora> situacoes = [];
        foreach (IGrouping<Guid?, BancaDaAnalise> lugar in BancasPorLugar(analises))
        {
            IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = await composicoes
                .ListarParaLeituraAsync(processoId, faseId, lugar.Key, Ids(lugar), cancellationToken).ConfigureAwait(false);
            foreach (BancaDaAnalise banca in lugar)
            {
                situacoes[banca.Id] = Situacao(banca, lidas.GetValueOrDefault(banca.Id), emExercicio, instante);
            }
        }

        return situacoes;
    }

    // A chave é a etapa; nula, a própria fase.
    private static IEnumerable<IGrouping<Guid?, BancaDaAnalise>> BancasPorLugar(IReadOnlyCollection<AnaliseComBancas> analises) =>
        analises.SelectMany(static analise => analise.Bancas, static (analise, banca) => (analise.EtapaId, Banca: banca))
            .GroupBy(static item => item.EtapaId, static item => item.Banca);

    private static SituacaoDaBancaAgora Situacao(
        BancaDaAnalise banca, ComposicaoDaBanca? composicao, IReadOnlyList<DesignacaoNaBanca> emExercicio, DateTimeOffset instante) => composicao is null
            ? new(false, [])
            : new(composicao.ProntaParaReceberConvocados(banca.Composicao, instante), composicao.IntegrantesEmExercicio(
                [.. emExercicio.Where(designacao => designacao.BancaId == banca.Id)], instante));

    private static Guid[] Ids(IEnumerable<BancaDaAnalise> bancas) => [.. bancas.Select(static banca => banca.Id).Distinct()];
}
