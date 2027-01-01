namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal sealed record MotivosDaEntrevista(IReadOnlyList<CodigoComRotulo<MotivoDaEsperaPorEntrevista>> Espera,
    IReadOnlyList<CodigoComRotulo<MotivoParaRemarcarEntrevista>> Remarcacao);

/// <summary>Apura os motivos das entrevistas das convocações exibidas.</summary>
public sealed class MotivosDasEntrevistas(LeituraDaMarcacaoDasEntrevistas leitura, LeituraDasRegrasDaChamada chamadas,
    ISessoesDasConvocacoes sessoes, IComposicaoDaBancaRepository composicoes, TimeProvider relogio)
{
    internal async Task<IReadOnlyDictionary<Guid, MotivosDaEntrevista>> ApurarAsync(Guid processoId,
        IReadOnlyList<ConvocacaoNaAnalise> linhas, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        ConvocacaoNaAnalise[] entrevistas = [.. linhas.Where(static l => TemEntrevistaPorVideo(l.Convocado.DaChamada.Analise.ComoDevida()))];
        if (entrevistas.Length == 0) return new Dictionary<Guid, MotivosDaEntrevista>();
        IReadOnlyList<SessaoDaConvocacao> marcadas = await sessoes.LerAsync(processoId, [.. entrevistas.Select(static l => l.IdDaLinha)], agora, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PrimeiroDiaPermitido> dias = await chamadas.PrimeirosDiasAsync(processoId,
            entrevistas.Select(static l => l.Convocado.Convocacao.ChamadaId).Distinct(), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, MotivosDaEntrevista> resultado = [];
        foreach (IGrouping<Guid, ConvocacaoNaAnalise> grupo in entrevistas.GroupBy(static l => l.Convocado.Convocacao.ChamadaId))
            await ApurarChamadaAsync(processoId, grupo, marcadas, dias[grupo.Key], agora, resultado, cancellationToken).ConfigureAwait(false);
        return resultado;
    }

    /// <summary>A entrevista marcada à mão pode precisar de outro horário mesmo quando a análise tem também banca presencial.</summary>
    private static bool TemEntrevistaPorVideo(AnaliseDevida analise) => analise.Bancas.Any(EncaminhamentoDaConvocacaoAsBancas.EhPorVideo);

    private async Task ApurarChamadaAsync(Guid processoId, IGrouping<Guid, ConvocacaoNaAnalise> grupo,
        IReadOnlyList<SessaoDaConvocacao> marcadas, PrimeiroDiaPermitido dia, DateTimeOffset agora,
        Dictionary<Guid, MotivosDaEntrevista> resultado, CancellationToken cancellationToken)
    {
        ConvocacaoNaAnalise primeira = grupo.First();
        AnaliseDevida analise = primeira.Convocado.DaChamada.Analise.ComoDevida();
        IReadOnlyList<CodigoComRotulo<MotivoDaEsperaPorEntrevista>> espera = await EsperaAsync(
            processoId, grupo, analise, dia, agora, cancellationToken).ConfigureAwait(false);
        SessaoDaConvocacao[] daChamada = [.. marcadas.Where(s => grupo.Any(l => l.IdDaLinha == s.ConvocacaoId && l.BancaId == s.Sessao.BancaId))];
        IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = daChamada.Length == 0 ? new Dictionary<Guid, ComposicaoDaBanca>()
            : await composicoes.ListarParaLeituraAsync(processoId, analise.FaseId, analise.EtapaId,
                [.. daChamada.Select(static s => s.Sessao.BancaId).Distinct()], cancellationToken).ConfigureAwait(false);
        foreach (ConvocacaoNaAnalise linha in grupo)
            resultado[linha.IdDaLinha] = Montar(linha, daChamada, analise, dia, lidas, espera);
    }

    private async Task<IReadOnlyList<CodigoComRotulo<MotivoDaEsperaPorEntrevista>>> EsperaAsync(Guid processoId,
        IGrouping<Guid, ConvocacaoNaAnalise> grupo, AnaliseDevida analise, PrimeiroDiaPermitido dia,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (!EncaminhamentoDaConvocacaoAsBancas.EhEntrevista(analise)
            || !grupo.Any(static l => l.Situacao == SituacaoNaAnalise.EsperaDistribuicao)) return [];
        (TrabalhoDasBancas trabalho, List<BancaParaEntrevista> bancas) = await leitura.LerBancasAsync(processoId, grupo.Key,
            grupo.First().Convocado.Convocacao.NumeroDaChamada, analise, agora, cancellationToken).ConfigureAwait(false);
        return [.. EscolhaDaEntrevista.Escolher(agora, dia, trabalho, bancas).Motivos.Select(CodigoComRotulo<MotivoDaEsperaPorEntrevista>.De)];
    }

    private static MotivosDaEntrevista Montar(ConvocacaoNaAnalise linha, SessaoDaConvocacao[] sessoes, AnaliseDevida analise,
        PrimeiroDiaPermitido dia, IReadOnlyDictionary<Guid, ComposicaoDaBanca> composicoes,
        IReadOnlyList<CodigoComRotulo<MotivoDaEsperaPorEntrevista>> espera)
    {
        SessaoDaConvocacao? marcada = sessoes.SingleOrDefault(s => s.ConvocacaoId == linha.IdDaLinha);
        IReadOnlyList<CodigoComRotulo<MotivoParaRemarcarEntrevista>> remarcacao = [];
        if (marcada is not null)
        {
            BancaDaAnalise banca = analise.Bancas.First(b => b.Id == marcada.Sessao.BancaId);
            ComposicaoDaBanca composicao = composicoes.GetValueOrDefault(banca.Id) ?? new(banca.Id, [], []);
            remarcacao = [.. EscolhaDaEntrevista.MotivosParaRemarcar(marcada.Sessao, dia, composicao, banca.Composicao)
                .Select(CodigoComRotulo<MotivoParaRemarcarEntrevista>.De)];
        }
        return new(linha.Situacao == SituacaoNaAnalise.EsperaDistribuicao ? espera : [], remarcacao);
    }
}
