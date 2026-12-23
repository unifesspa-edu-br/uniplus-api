namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Aplica às notas lidas do ENEM as notas que o recurso corrigiu. A correção só melhora: sem área melhor, a avaliação fica como
/// foi lida. Quem não tinha resultado no INEP passa a tê-lo só quando o recurso traz as cinco áreas, e a avaliação anterior
/// dessa edição é descartada.
/// </summary>
internal static class NotasComCorrecaoDeRecurso
{
    internal static (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<EvidenciasDaInscricaoDoInep> Evidencias) Aplicar(
        IReadOnlyList<AvaliacaoVigente> avaliacoes, IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias,
        IReadOnlyList<NotaCorrigidaPorRecurso> corrigidas, ILookup<Guid, Guid> ofertasPorInscricao, EditalParaApuracaoDaNota edital)
    {
        if (corrigidas.Count == 0) { return (avaliacoes, evidencias); }
        CorrecaoDaEdicao[] correcoes = Aplicaveis(corrigidas, evidencias);
        HashSet<(Guid, int)> semResultado = [.. correcoes.Where(static c => c.SubstituiOResultado).Select(static c => (c.InscricaoId, c.Edicao.Ano))];
        AvaliacaoVigente[] mantidas = Mantidas(avaliacoes, correcoes, semResultado, edital);
        AvaliacaoVigente[] todas = [.. mantidas, .. Criadas(mantidas, correcoes, ofertasPorInscricao, edital)];
        return (Ordenar(todas), [.. evidencias.Select(item => ComOResultadoDoRecurso(item, semResultado))]);
    }

    // A correção só vale onde há evidência da mesma inscrição e do mesmo ano do exame, com resultado no INEP ou sem ele.
    private static CorrecaoDaEdicao[] Aplicaveis(
        IReadOnlyList<NotaCorrigidaPorRecurso> corrigidas, IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias)
    {
        Dictionary<(Guid, int), FormaDaEvidenciaDoInep> formas = evidencias
            .SelectMany(static item => item.Evidencias.Select(evidencia => (Chave: (item.InscricaoId, evidencia.EdicaoDoExame), evidencia.Forma)))
            .ToDictionary(static item => item.Chave, static item => item.Forma);
        return [.. corrigidas.GroupBy(static nota => (nota.InscricaoId, nota.Edicao))
            .Select(grupo => CorrecaoDaEdicao.De(grupo.Key.InscricaoId, grupo.Key.Edicao, [.. grupo.Select(static nota => nota.Area)], formas))
            .OfType<CorrecaoDaEdicao>()];
    }

    private static AvaliacaoVigente[] Mantidas(IReadOnlyList<AvaliacaoVigente> avaliacoes, CorrecaoDaEdicao[] correcoes,
        HashSet<(Guid, int)> semResultado, EditalParaApuracaoDaNota edital)
    {
        Dictionary<(Guid, EdicaoDoEnemDaNota), CorrecaoDaEdicao> porEdicao = correcoes.ToDictionary(static c => (c.InscricaoId, c.Edicao));
        return [.. avaliacoes.Where(lida => !semResultado.Contains((lida.InscricaoId, lida.Edicao.Ano)))
            .Select(lida => porEdicao.TryGetValue((lida.InscricaoId, lida.Edicao), out CorrecaoDaEdicao? correcao)
                ? Corrigida(lida, correcao, edital)
                : lida)];
    }

    // Cada oferta corrige com as próprias áreas lidas; a avaliação em conflito não muda. Reapurar com os pesos do edital vigente
    // não piora a nota corrigida área a área: os pesos não mudam depois do fim das inscrições (UNI-REQ-0212, ADR-0149 Emenda 4),
    // e com os mesmos pesos trocar uma área por nota maior não reduz a média.
    private static AvaliacaoVigente Corrigida(AvaliacaoVigente lida, CorrecaoDaEdicao correcao, EditalParaApuracaoDaNota edital)
    {
        if (lida.Situacao != SituacaoDaAvaliacao.Apurada) { return lida; }
        AreaDaAvaliacao[] areas = [.. lida.Areas.Select(correcao.MaiorEntre)];
        return areas.SequenceEqual(lida.Areas) ? lida : Apurada(correcao, lida.OfertaCursoId, areas, edital);
    }

    private static IEnumerable<AvaliacaoVigente> Criadas(AvaliacaoVigente[] mantidas, CorrecaoDaEdicao[] correcoes,
        ILookup<Guid, Guid> ofertasPorInscricao, EditalParaApuracaoDaNota edital)
    {
        HashSet<(Guid, Guid, EdicaoDoEnemDaNota)> avaliadas = [.. mantidas.Select(static a => (a.InscricaoId, a.OfertaCursoId, a.Edicao))];
        return correcoes.Where(static correcao => correcao.TrazAsCincoAreas)
            .SelectMany(correcao => ofertasPorInscricao[correcao.InscricaoId]
                .Where(oferta => !avaliadas.Contains((correcao.InscricaoId, oferta, correcao.Edicao)))
                .Select(oferta => Apurada(correcao, oferta, correcao.Areas, edital)));
    }

    private static AvaliacaoVigente Apurada(
        CorrecaoDaEdicao correcao, Guid oferta, IReadOnlyList<AreaDaAvaliacao> areas, EditalParaApuracaoDaNota edital)
    {
        string grupo = ApuracaoDaNotaDoEnem.GrupoDa(edital.GrupoPorOferta, oferta);
        AreaDaAvaliacao[] ordenadas = [.. AreaDoEnem.Todas.Select(
            codigo => areas.First(area => string.Equals(area.AreaCodigo, codigo, StringComparison.Ordinal)))];
        MediaPonderada media = ApuracaoDaNotaDoEnem.Apurar(
            [.. ordenadas.Select(static area => new ResultadoDaAreaNoRetorno(area.AreaCodigo, area.Nota, area.Situacao))],
            ApuracaoDaNotaDoEnem.PesosDo(edital.Quadro, grupo));
        return new(correcao.InscricaoId, oferta, grupo, correcao.Edicao, SituacaoDaAvaliacao.Apurada, media, ordenadas);
    }

    private static AvaliacaoVigente[] Ordenar(AvaliacaoVigente[] avaliacoes) =>
        [.. avaliacoes.OrderBy(static a => a.InscricaoId).ThenBy(static a => a.OfertaCursoId).ThenBy(static a => a.Edicao.Ano)
            .ThenBy(static a => a.Edicao.Codigo, StringComparer.Ordinal)];

    private static EvidenciasDaInscricaoDoInep ComOResultadoDoRecurso(EvidenciasDaInscricaoDoInep item, HashSet<(Guid, int)> semResultado) =>
        item.Evidencias.Any(evidencia => semResultado.Contains((item.InscricaoId, evidencia.EdicaoDoExame)))
            ? item with
            {
                Evidencias = [.. item.Evidencias.Select(evidencia => semResultado.Contains((item.InscricaoId, evidencia.EdicaoDoExame))
                    ? EvidenciaDoRetornoDoInep.ComResultado(evidencia.EdicaoDoExame)
                    : evidencia)],
            }
            : item;

    /// <summary>As notas corrigidas de uma inscrição numa edição, que há como aplicar.</summary>
    private sealed record CorrecaoDaEdicao(
        Guid InscricaoId, EdicaoDoEnemDaNota Edicao, AreaDaAvaliacao[] Areas, bool SubstituiOResultado)
    {
        public bool TrazAsCincoAreas => CincoAreas(Areas);

        public static CorrecaoDaEdicao? De(Guid inscricaoId, EdicaoDoEnemDaNota edicao, AreaDaAvaliacao[] areas,
            Dictionary<(Guid, int), FormaDaEvidenciaDoInep> formas)
        {
            if (!formas.TryGetValue((inscricaoId, edicao.Ano), out FormaDaEvidenciaDoInep forma)) { return null; }
            bool substitui = forma == FormaDaEvidenciaDoInep.SemResultado && CincoAreas(areas);
            return substitui || forma == FormaDaEvidenciaDoInep.ComResultado ? new(inscricaoId, edicao, areas, substitui) : null;
        }

        // No empate de nota e situação da prova vale a lida do INEP.
        public AreaDaAvaliacao MaiorEntre(AreaDaAvaliacao lida) =>
            Areas.FirstOrDefault(area => string.Equals(area.AreaCodigo, lida.AreaCodigo, StringComparison.Ordinal)) is { } corrigida
                && OrdemDaNotaDaArea.De(corrigida).CompareTo(OrdemDaNotaDaArea.De(lida)) > 0
                    ? corrigida
                    : lida;

        private static bool CincoAreas(AreaDaAvaliacao[] areas) =>
            AreaDoEnem.Todas.All(codigo => areas.Any(area => string.Equals(area.AreaCodigo, codigo, StringComparison.Ordinal)));
    }
}
