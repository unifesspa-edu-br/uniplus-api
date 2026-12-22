namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As declarações que a versão vigente não tinha e que a retificação mantém ausentes, e os lugares cuja avaliação já começou nessa versão.</summary>
public sealed record DeclaracoesMantidasAusentes
{
    private readonly HashSet<LugarDaDecisao> _avaliacoesIniciadas;
    private readonly HashSet<ChaveLocal> _etapas;
    private readonly HashSet<(ChaveLocal Lugar, ChaveLocal Banca)> _bancasDasFases;
    private readonly HashSet<(ChaveLocal Lugar, ChaveLocal Banca)> _bancasDasEtapas;

    private DeclaracoesMantidasAusentes(HashSet<ChaveLocal> etapas,
        HashSet<(ChaveLocal, ChaveLocal)> bancasDasFases, HashSet<(ChaveLocal, ChaveLocal)> bancasDasEtapas,
        HashSet<LugarDaDecisao> avaliacoesIniciadas)
    {
        _avaliacoesIniciadas = avaliacoesIniciadas;
        _etapas = etapas;
        _bancasDasFases = bancasDasFases;
        _bancasDasEtapas = bancasDasEtapas;
    }

    public bool RegraDoMomentoDoRemanejamento { get; init; }

    public static DeclaracoesMantidasAusentes Nenhuma() => new([], [], [], []);

    /// <summary>Usa o andamento calculado para a versão vigente no instante da operação.</summary>
    public static DeclaracoesMantidasAusentes DaVersao(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(andamento);
        FaseCronograma[] fases = [.. cronograma.CronogramaFases.Where(fase => andamento.Da(fase) != AndamentoDaFase.PorComecar)];
        EtapaProcesso[] etapas = [.. avaliacao.Etapas.Where(etapa => fases.Any(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal)))];
        return new(
            [.. etapas.Where(static etapa => etapa.CondicaoDoPublico is null).Select(static etapa => etapa.Chave)],
            [.. fases.SelectMany(fase => fase.BancasRequeridas.Where(banca => cronograma.ConferenciasDasBancas.Buscar(banca.Chave)?.Modalidades is null)
                .Select(banca => (fase.Chave, banca.Chave)))],
            [.. etapas.SelectMany(etapa => etapa.Bancas.Where(banca => avaliacao.ConferenciasDasBancas.Buscar(banca.Chave)?.Modalidades is null)
                .Select(banca => (etapa.Chave, banca.Chave)))],
            LugaresComAvaliacaoIniciada(cronograma, avaliacao, andamento));
    }

    public static DeclaracoesMantidasAusentes DaVersao(ConfiguracaoPublicada configuracao, AndamentoDasFases andamento, bool mudaOPreenchimento)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento) with
        {
            RegraDoMomentoDoRemanejamento = !mudaOPreenchimento && configuracao.Vagas.Preenchimento is { RegraDoMomento: null }
                && PublicacaoDoResultadoDaClassificacao.JaOcorreu(andamento),
        };
    }

    private static HashSet<LugarDaDecisao> LugaresComAvaliacaoIniciada(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, AndamentoDasFases andamento) =>
        [.. LugaresDaDecisao.Das(cronograma.CronogramaFases, avaliacao.Etapas).Lugares
            .Select(static lugar => lugar.Lugar).Where(andamento.Dados.FasesIniciadas.AvaliacaoComecou)];

    public bool AvaliacaoComecouEm(LugarDaDecisao lugar) => _avaliacoesIniciadas.Contains(lugar);

    public bool CondicaoDaEtapa(ChaveLocal etapa) => _etapas.Contains(etapa);

    public bool ModalidadesDaBancaDaFase(ChaveLocal fase, ChaveLocal banca) => _bancasDasFases.Contains((fase, banca));

    public bool ModalidadesDaBancaDaEtapa(ChaveLocal etapa, ChaveLocal banca) => _bancasDasEtapas.Contains((etapa, banca));
}
