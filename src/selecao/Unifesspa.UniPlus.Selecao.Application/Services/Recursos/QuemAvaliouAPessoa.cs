namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quem avaliou a pessoa na decisão que cada julgamento contesta: a da mesma inscrição, no mesmo item e na mesma chamada.
/// É o único lugar que define o que conta como ter avaliado. Fora de chamada o sistema não sabe quem avaliou. Chame com o
/// acesso já conferido: o que devolve não vai a resposta nem a log.
/// </summary>
public sealed class QuemAvaliouAPessoa(
    IAvaliacoesDaConvocacaoRepository avaliacoes,
    IResultadosDasAvaliacoesRepository resultados,
    IConvocacaoReader convocacoes)
{
    /// <summary>O último parecer da decisão contestada, por julgamento.</summary>
    internal async Task<IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada>> UltimoParecerAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid[]> avaliacoesDasDecisoes = await AvaliacoesDasDecisoesAsync(decisoes, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ParecerDaDecisaoContestada> porJulgamento = [];
        foreach (JulgamentoDeRecurso julgamento in decisoes.Select(static decisao => decisao.Julgamento))
        {
            Guid[] ids = avaliacoesDasDecisoes.GetValueOrDefault(julgamento.Id) ?? [];
            UltimoParecer? parecer = ids.Length > 0
                ? await avaliacoes.ObterUltimoRegistradoAsync(ids, cancellationToken).ConfigureAwait(false)
                : null;
            porJulgamento[julgamento.Id] = parecer is not null ? ParecerDaDecisaoContestada.Conhecido(parecer)
                : ids.Length == 0 && await NaoHouveEnvioAsync(julgamento, cancellationToken).ConfigureAwait(false)
                    ? ParecerDaDecisaoContestada.SemParecer : ParecerDaDecisaoContestada.Desconhecido;
        }

        return porJulgamento;
    }

    /// <returns>Por julgamento, um resultado para cada decisão informada.</returns>
    internal async Task<IReadOnlyDictionary<Guid, QuemAvaliou>> ObterAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid[]> daDecisao = await AvaliacoesDasDecisoesAsync(decisoes, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, PessoaDaBanca> pessoas = await avaliacoes.ListarQuemAvaliouAsync(
            [.. daDecisao.Values.SelectMany(static ids => ids).Distinct()], cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, QuemAvaliou> porJulgamento = [];
        foreach (JulgamentoDeRecurso julgamento in decisoes.Select(static decisao => decisao.Julgamento))
        {
            porJulgamento[julgamento.Id] = daDecisao.GetValueOrDefault(julgamento.Id) is { Length: > 0 } ids
                ? DasAvaliacoes(ids, pessoas)
                : await SemAvaliacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }

        return porJulgamento;
    }

    // Com alguma avaliação sem ninguém registrado, o conhecimento é incompleto: quem a fez pode estar na banca.
    private static QuemAvaliou DasAvaliacoes(Guid[] avaliacaoIds, ILookup<Guid, PessoaDaBanca> pessoas)
    {
        IEnumerable<PessoaDaBanca> registradas = avaliacaoIds.SelectMany(id => pessoas[id]);
        return Array.TrueForAll(avaliacaoIds, pessoas.Contains)
            ? QuemAvaliou.Conhecido(registradas)
            : QuemAvaliou.Incompleto(registradas);
    }

    // Uma leitura por chamada, com todas as inscrições dela.
    private async Task<Dictionary<Guid, Guid[]>> AvaliacoesDasDecisoesAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid[]> porJulgamento = [];
        foreach (IGrouping<ChamadaAvaliada, DecisaoAConferir> daChamada in decisoes
            .Where(static decisao => decisao.Julgamento.ChamadaId is not null).GroupBy(Chamada))
        {
            ILookup<Guid, AvaliacaoNaAnalise> porInscricao = (await avaliacoes.ListarDasInscricoesAsync(daChamada.Key,
                [.. daChamada.Select(static decisao => decisao.Julgamento.InscricaoId).Distinct()], cancellationToken)
                .ConfigureAwait(false)).ToLookup(static avaliacao => avaliacao.InscricaoId);
            foreach (DecisaoAConferir decisao in daChamada)
            {
                porJulgamento[decisao.Julgamento.Id] = DoItem(decisao, porInscricao[decisao.Julgamento.InscricaoId]);
            }
        }

        return porJulgamento;
    }

    private static ChamadaAvaliada Chamada(DecisaoAConferir decisao) =>
        new(decisao.Julgamento.ProcessoSeletivoId, decisao.VersaoRegenteId, decisao.Julgamento.ChamadaId!.Value);

    // A primeira banca declarada identifica a análise, e todas as bancas dela avaliam o mesmo item.
    private static Guid[] DoItem(DecisaoAConferir decisao, IEnumerable<AvaliacaoNaAnalise> daInscricao)
    {
        IReadOnlySet<Guid> avaliadoras = EscolhaDaBancaDoRecurso.AvaliadorasDaDecisao(
            decisao.Configuracao.Cronograma, decisao.Configuracao.Avaliacao, decisao.Julgamento.Contestada);
        return [.. daInscricao.Where(avaliacao => avaliadoras.Contains(avaliacao.PrimeiraBancaDaAnaliseId))
            .Select(static avaliacao => avaliacao.AvaliacaoId)];
    }

    // Sem avaliação, só se sabe que ninguém avaliou quando o preliminar registra que a pessoa não enviou os documentos.
    private async Task<QuemAvaliou> SemAvaliacaoAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        await NaoHouveEnvioAsync(julgamento, cancellationToken).ConfigureAwait(false)
            ? QuemAvaliou.Conhecido([])
            : QuemAvaliou.Desconhecido;

    private async Task<bool> NaoHouveEnvioAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        if (julgamento is not { TipoDeDecisao: TipoMotivoDeDecisao.AnaliseDocumental, ChamadaId: { } chamadaId }) { return false; }

        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes
            .DaInscricaoAsync(julgamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return daInscricao.SingleOrDefault(convocacao =>
                convocacao.ChamadaId == chamadaId && convocacao.ProcessoSeletivoId == julgamento.ProcessoSeletivoId) is { } daChamada
            && await resultados.NaoConcluiuOEnvioAsync(julgamento.InscricaoId, daChamada.Id, cancellationToken).ConfigureAwait(false);
    }
}
