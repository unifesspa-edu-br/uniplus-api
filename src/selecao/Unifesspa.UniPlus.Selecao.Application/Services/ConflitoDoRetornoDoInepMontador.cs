namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Desempate;
using Domain.ProcessosSeletivos.Eliminacao;
using Domain.Services;
using Domain.ValueObjects;

using DTOs.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public static class ConflitoDoRetornoDoInepMontador
{
    public static IReadOnlyList<ConflitoDoRetornoDoInepDto> Montar(IReadOnlyList<ConflitoDoRetornoDoInep> conflitos,
        ConfiguracaoPublicada configuracao, bool podeConsultarIdentificadores, Guid etapaId, int edicao)
    {
        ArgumentNullException.ThrowIfNull(conflitos);
        ArgumentNullException.ThrowIfNull(configuracao);
        PrecisaoDaNotaDoEdital precisao = PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(configuracao.Avaliacao.Classificacao);
        IReadOnlyList<string> areas = RegrasDoDesempate.AreasNaOrdemDoDesempate(RegrasDoDesempate.EmOrdem(configuracao.Avaliacao.CriteriosDesempate));
        return [.. conflitos.Select(c => MontarConflito(c, precisao, areas, podeConsultarIdentificadores, configuracao, etapaId, edicao))
            .OrderByDescending(static c => c.Pendente)];
    }

    private static ConflitoDoRetornoDoInepDto MontarConflito(ConflitoDoRetornoDoInep conflito,
        PrecisaoDaNotaDoEdital precisao, IReadOnlyList<string> areas, bool podeConsultarIdentificadores,
        ConfiguracaoPublicada configuracao, Guid etapaId, int edicao)
    {
        CursoDoConflitoDto[] cursos = [.. conflito.CursosAtuais.Select(c => MontarCurso(conflito, c, precisao, areas, configuracao, etapaId, edicao))];
        return new(conflito.OcorrenciaId, conflito.InscricaoId, conflito.NumeroDeInscricao, conflito.Vigente,
            cursos.Any(static c => c.DecisaoVigente is null),
            [.. conflito.Linhas.Select(l => MontarLinha(l, conflito.Linhas, podeConsultarIdentificadores))], cursos);
    }

    private static LinhaDoConflitoDto MontarLinha(LinhaDoConflito linha, IReadOnlyList<LinhaDoConflito> linhas, bool podeConsultar) =>
        new(linha.NumeroDaLinha, podeConsultar ? ItensDaInscricao.MascaraTotal : null,
            [.. linhas.Where(l => l.Id != linha.Id && string.Equals(l.NumeroDeInscricaoNoEnem, linha.NumeroDeInscricaoNoEnem, StringComparison.Ordinal))
                .Select(static l => l.NumeroDaLinha)],
            [.. linha.Notas.Select(static n => new NotaDoConflitoDto(n.AreaCodigo, n.Nota, CodigoComRotulo<Domain.Enums.SituacaoDaProvaNoEnem>.De(n.Situacao)))]);

    private static CursoDoConflitoDto MontarCurso(ConflitoDoRetornoDoInep conflito, Guid cursoId,
        PrecisaoDaNotaDoEdital precisao, IReadOnlyList<string> areas, ConfiguracaoPublicada configuracao, Guid etapaId, int edicao)
    {
        LinhaComValorNoCurso[] linhas = [.. conflito.Linhas.SelectMany(l => ValoresDaLinha(l, cursoId, precisao))];
        IReadOnlyList<RegraEliminacao> regras = configuracao.Avaliacao.Classificacao?.RegrasEliminacao.ToList() ?? [];
        LinhaComValorNoCurso[] concorrentes = [.. linhas.Where(l => Concorre(conflito, l, regras, etapaId, edicao))];
        IndicacaoNoCurso indicacao = IndicacaoDaLinhaPorCurso.Indicar(concorrentes, areas);
        DecisaoVigenteDoConflito? decisao = conflito.Decisoes.FirstOrDefault(d => d.OfertaCursoId == cursoId);
        return new(cursoId, [.. linhas.Select(static l => new ValorDaLinhaDoConflitoDto(l.NumeroDaLinha, l.ValorNaPrecisao))],
            indicacao.NumeroDaLinhaIndicada, CodigoComRotulo<MotivoDaIndicacaoDaNota>.De(indicacao.Motivo), indicacao.AreaQueDecidiu,
            decisao is null ? null : new(decisao.Id, decisao.NumeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm));
    }

    private static bool Concorre(ConflitoDoRetornoDoInep conflito, LinhaComValorNoCurso valor,
        IReadOnlyList<RegraEliminacao> regras, Guid etapaId, int edicao)
    {
        LinhaDoConflito linha = conflito.Linhas.Single(l => l.NumeroDaLinha == valor.NumeroDaLinha);
        AreaDaAvaliacao[] areas = [.. linha.Notas.Select(static nota => new AreaDaAvaliacao(nota.AreaCodigo, nota.Nota, nota.Situacao))];
        AvaliacaoParaEliminacao avaliacao = new(areas, EvidenciaDoRetornoDoInep.ComResultado(edicao),
            [new ResultadoNaEtapa(etapaId, valor.ValorNaPrecisao, false)]);
        return ApuracaoDasEliminacoes.Apurar(regras, avaliacao).Count == 0;
    }

    private static IEnumerable<LinhaComValorNoCurso> ValoresDaLinha(LinhaDoConflito linha, Guid cursoId, PrecisaoDaNotaDoEdital precisao) =>
        linha.Avaliacoes.Where(a => a.OfertaCursoId == cursoId).Select(a =>
            new LinhaComValorNoCurso(linha.NumeroDaLinha, precisao.Cortar(new MediaPonderada(a.SomaPonderada, a.SomaDosPesos)),
                linha.Notas.ToDictionary(static n => n.AreaCodigo, static n => n.Nota, StringComparer.Ordinal)));
}
