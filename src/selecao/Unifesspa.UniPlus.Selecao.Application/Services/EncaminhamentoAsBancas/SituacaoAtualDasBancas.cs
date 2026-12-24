namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Diz, para mostrar, se cada banca das análises está pronta e quem está em exercício nela. A quantidade de consultas depende só de em
/// quantos lugares (a fase e as etapas dela) as análises acontecem, e não de quantas são as bancas.
/// </summary>
public sealed class SituacaoAtualDasBancas(
    IComposicaoDaBancaRepository composicoes, IDesignacoesDeQuemAvaliaRepository designacoes, ICadastroDaBancaRepository cadastros)
{
    /// <summary>
    /// A banca que o processo não tem mais não está pronta e vem sem ninguém. A que a unidade encerrou não está pronta, mesmo completa, e
    /// vem com quem está em exercício nela.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, SituacaoDaBancaAgora>> LerAsync(Guid processoId, Guid faseId,
        IReadOnlyCollection<AnaliseComBancas> analises, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] todas = Ids(analises.SelectMany(static analise => analise.Bancas));
        IReadOnlyList<DesignacaoNaBanca> emExercicio = await designacoes
            .ListarEmExercicioAsync(todas, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> encerradas = await cadastros.ListarEncerradasAsync(processoId, todas, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SituacaoDaBancaAgora> situacoes = [];
        foreach ((BancaDaAnalise banca, ComposicaoDaBanca? composicao) in
            await ComAComposicaoAsync(processoId, faseId, analises, cancellationToken).ConfigureAwait(false))
        {
            SituacaoDaBancaAgora situacao = Situacao(banca, composicao, emExercicio, instante);
            situacoes[banca.Id] = situacao with { Pronta = situacao.Pronta && !encerradas.Contains(banca.Id) };
        }

        return situacoes;
    }

    private async Task<IReadOnlyList<(BancaDaAnalise Banca, ComposicaoDaBanca? Composicao)>> ComAComposicaoAsync(
        Guid processoId, Guid faseId, IReadOnlyCollection<AnaliseComBancas> analises, CancellationToken cancellationToken)
    {
        List<(BancaDaAnalise, ComposicaoDaBanca?)> bancas = [];
        foreach (IGrouping<Guid?, BancaDaAnalise> lugar in BancasPorLugar(analises))
        {
            IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = await composicoes
                .ListarParaLeituraAsync(processoId, faseId, lugar.Key, Ids(lugar), cancellationToken).ConfigureAwait(false);
            bancas.AddRange(lugar.Select(banca => (banca, lidas.GetValueOrDefault(banca.Id))));
        }

        return bancas;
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
