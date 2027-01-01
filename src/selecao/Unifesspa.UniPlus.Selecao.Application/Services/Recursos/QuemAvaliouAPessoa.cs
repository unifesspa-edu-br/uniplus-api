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
/// acesso já conferido: o que devolve não vai a resposta nem a log. Quem falta à sessão não foi avaliado; sem falta registrada e sem
/// parecer, não se sabe.
/// </summary>
public sealed class QuemAvaliouAPessoa(
    IAvaliacoesDaConvocacaoRepository avaliacoes,
    IResultadosDasAvaliacoesRepository resultados,
    IConvocacaoReader convocacoes,
    IAgendaDasBancasRepository agenda)
{
    /// <summary>O último parecer da decisão contestada, por julgamento.</summary>
    internal async Task<IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada>> UltimoParecerAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid[]> avaliacoesDasDecisoes = await AvaliacoesDasDecisoesAsync(decisoes, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, UltimoParecer?> pareceres = await PareceresAsync(avaliacoesDasDecisoes, cancellationToken).ConfigureAwait(false);
        Guid[] semParecer = [.. avaliacoesDasDecisoes.Where(par => pareceres[par.Key] is null)
            .SelectMany(static par => par.Value).Distinct()];
        HashSet<Guid> faltas = await FaltasAsync(semParecer, cancellationToken).ConfigureAwait(false);
        return await ResultadosDosPareceresAsync(decisoes, avaliacoesDasDecisoes, pareceres, faltas, cancellationToken).ConfigureAwait(false);
    }

    // Sem falta registrada e sem parecer, não se sabe se houve avaliação.
    private async Task<Dictionary<Guid, ParecerDaDecisaoContestada>> ResultadosDosPareceresAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, Dictionary<Guid, Guid[]> avaliacoesDasDecisoes,
        Dictionary<Guid, UltimoParecer?> pareceres, HashSet<Guid> faltas, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ParecerDaDecisaoContestada> porJulgamento = [];
        foreach (JulgamentoDeRecurso julgamento in decisoes.Select(static decisao => decisao.Julgamento))
        {
            Guid[] ids = avaliacoesDasDecisoes.GetValueOrDefault(julgamento.Id) ?? [];
            UltimoParecer? parecer = pareceres.GetValueOrDefault(julgamento.Id);
            porJulgamento[julgamento.Id] = parecer is not null ? ParecerDaDecisaoContestada.Conhecido(parecer)
                : await NinguemAvaliouAsync(julgamento, ids, faltas, cancellationToken).ConfigureAwait(false)
                    ? ParecerDaDecisaoContestada.SemParecer : ParecerDaDecisaoContestada.Desconhecido;
        }

        return porJulgamento;
    }

    // A pessoa faltou em todas as avaliações da decisão ou, sem avaliação nenhuma, não enviou os documentos.
    private async Task<bool> NinguemAvaliouAsync(
        JulgamentoDeRecurso julgamento, Guid[] avaliacaoIds, HashSet<Guid> faltas, CancellationToken cancellationToken) =>
        avaliacaoIds.Length > 0
            ? Array.TrueForAll(avaliacaoIds, faltas.Contains)
            : await NaoHouveEnvioAsync(julgamento, cancellationToken).ConfigureAwait(false);

    private async Task<Dictionary<Guid, UltimoParecer?>> PareceresAsync(
        Dictionary<Guid, Guid[]> avaliacoesDasDecisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, UltimoParecer?> pareceres = [];
        foreach ((Guid julgamentoId, Guid[] ids) in avaliacoesDasDecisoes)
        {
            pareceres[julgamentoId] = ids.Length == 0 ? null
                : await avaliacoes.ObterUltimoRegistradoAsync(ids, cancellationToken).ConfigureAwait(false);
        }

        return pareceres;
    }

    /// <returns>Por julgamento, um resultado para cada decisão informada.</returns>
    internal async Task<IReadOnlyDictionary<Guid, QuemAvaliou>> ObterAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid[]> daDecisao = await AvaliacoesDasDecisoesAsync(decisoes, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, PessoaDaBanca> pessoas = await avaliacoes.ListarQuemAvaliouAsync(
            [.. daDecisao.Values.SelectMany(static ids => ids).Distinct()], cancellationToken).ConfigureAwait(false);
        Guid[] semRegistro = [.. daDecisao.Values.SelectMany(static ids => ids).Distinct().Where(id => !pessoas.Contains(id))];
        HashSet<Guid> faltas = await FaltasAsync(semRegistro, cancellationToken).ConfigureAwait(false);
        return await ResultadosDeQuemAvaliouAsync(decisoes, daDecisao, pessoas, faltas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Dictionary<Guid, QuemAvaliou>> ResultadosDeQuemAvaliouAsync(
        IReadOnlyList<DecisaoAConferir> decisoes, Dictionary<Guid, Guid[]> daDecisao,
        ILookup<Guid, PessoaDaBanca> pessoas, HashSet<Guid> faltas, CancellationToken cancellationToken)
    {
        Dictionary<Guid, QuemAvaliou> porJulgamento = [];
        foreach (JulgamentoDeRecurso julgamento in decisoes.Select(static decisao => decisao.Julgamento))
        {
            porJulgamento[julgamento.Id] = daDecisao.GetValueOrDefault(julgamento.Id) is { Length: > 0 } ids
                ? DasAvaliacoes(ids, pessoas, faltas)
                : await SemAvaliacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }

        return porJulgamento;
    }

    // Sem pessoa registrada nem falta vigente, não se sabe quem avaliou.
    private static QuemAvaliou DasAvaliacoes(Guid[] avaliacaoIds, ILookup<Guid, PessoaDaBanca> pessoas, HashSet<Guid> faltas)
    {
        IEnumerable<PessoaDaBanca> registradas = avaliacaoIds.SelectMany(id => pessoas[id]);
        return Array.TrueForAll(avaliacaoIds, id => pessoas.Contains(id) || faltas.Contains(id))
            ? QuemAvaliou.Conhecido(registradas)
            : QuemAvaliou.Incompleto(registradas);
    }

    private async Task<HashSet<Guid>> FaltasAsync(Guid[] ids, CancellationToken cancellationToken) => ids.Length == 0
        ? []
        : [.. (await agenda.ListarFaltasVigentesAsync(ids, cancellationToken).ConfigureAwait(false))
            .Select(static falta => falta.AvaliacaoId)];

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
