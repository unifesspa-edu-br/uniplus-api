namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record NotasDaDecisaoDeRecurso(IReadOnlyList<AvaliacaoDaEtapa> Avaliacoes, IReadOnlyList<LancamentoDeNota> Lancamentos)
{
    public static NotasDaDecisaoDeRecurso Apurar(JulgamentoDeRecurso julgamento, PropostaDoJulgamento proposta, ContextoDasNotasDaProposta contexto)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        ArgumentNullException.ThrowIfNull(proposta);
        ArgumentNullException.ThrowIfNull(contexto);
        List<AvaliacaoDaEtapa> avaliacoes = [];
        List<LancamentoDeNota> lancamentos = [];
        foreach (IGrouping<string, NotaDaProposta> edicao in proposta.Notas.GroupBy(n => n.EdicaoCodigo))
            ApurarEdicao(julgamento, edicao.ToArray(), contexto, avaliacoes, lancamentos);
        return new(avaliacoes, lancamentos);
    }

    private static void ApurarEdicao(JulgamentoDeRecurso julgamento, NotaDaProposta[] notas, ContextoDasNotasDaProposta contexto,
        List<AvaliacaoDaEtapa> avaliacoes, List<LancamentoDeNota> lancamentos)
    {
        AreaDaAvaliacao[] deferidas = [.. notas.Select(n => new AreaDaAvaliacao(n.AreaCodigo, n.Nota, n.Situacao))];
        HashSet<AreaDaAvaliacao> alteradas = [];
        foreach (AvaliacaoParaProposta curso in contexto.Avaliacoes.Where(a => a.Edicao.Codigo == notas[0].EdicaoCodigo && !a.TodasAsLinhasEliminadasNoCurso))
            ApurarCurso(julgamento, contexto.EtapaProcessoId, curso, deferidas, avaliacoes, alteradas);
        foreach (AreaDaAvaliacao area in alteradas)
            lancamentos.Add(LancamentoDeNota.RegistrarPorDecisaoDeRecurso(julgamento.Decisao!.Id, notas[0].EdicaoCodigo,
                julgamento.InscricaoId, contexto.EtapaProcessoId, area.AreaCodigo, area.Nota, area.Situacao));
    }

    private static void ApurarCurso(JulgamentoDeRecurso julgamento, Guid etapaId, AvaliacaoParaProposta curso, AreaDaAvaliacao[] deferidas,
        List<AvaliacaoDaEtapa> avaliacoes, HashSet<AreaDaAvaliacao> alteradas)
    {
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(curso.Preliminar, curso.Vigente, deferidas, curso.Pesos, false);
        if (resultado.Situacao != SituacaoDaReapuracaoDoEnem.Apurada) return;
        avaliacoes.Add(AvaliacaoDaEtapa.RegistrarPorDecisaoDeRecurso(julgamento.Decisao!.Id, curso.Edicao.Codigo,
            julgamento.InscricaoId, etapaId, curso.OfertaCursoId, curso.GrupoAreaEnemCodigo, resultado));
        foreach (AreaDaAvaliacao area in resultado.Areas.Where(a => deferidas.Contains(a) && (curso.Vigente is null || !curso.Vigente.Areas.Contains(a))))
            alteradas.Add(area);
    }
}
