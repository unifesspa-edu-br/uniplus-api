namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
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
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaId, edicao);
        return [.. conflitos.Select(c => MontarConflito(c, apuracao, podeConsultarIdentificadores))
            .OrderByDescending(static c => c.Pendente)];
    }

    private static ConflitoDoRetornoDoInepDto MontarConflito(ConflitoDoRetornoDoInep conflito,
        LinhasQueConcorremNoCurso apuracao, bool podeConsultarIdentificadores)
    {
        (CursoDoConflitoDto Curso, bool Pendente)[] cursos = [.. conflito.CursosAtuais.Select(c => MontarCurso(conflito, c, apuracao))];
        return new(conflito.OcorrenciaId, conflito.InscricaoId, conflito.NumeroDeInscricao, conflito.Vigente,
            cursos.Any(static c => c.Pendente),
            [.. conflito.Linhas.Select(l => MontarLinha(l, conflito.Linhas, podeConsultarIdentificadores))], [.. cursos.Select(c => c.Curso)]);
    }

    private static LinhaDoConflitoDto MontarLinha(LinhaDoConflito linha, IReadOnlyList<LinhaDoConflito> linhas, bool podeConsultar) =>
        new(linha.NumeroDaLinha, podeConsultar ? ItensDaInscricao.MascaraTotal : null,
            [.. linhas.Where(l => l.Id != linha.Id && string.Equals(l.NumeroDeInscricaoNoEnem, linha.NumeroDeInscricaoNoEnem, StringComparison.Ordinal))
                .Select(static l => l.NumeroDaLinha)],
            [.. linha.Notas.Select(static n => new NotaDoConflitoDto(n.AreaCodigo, n.Nota, CodigoComRotulo<Domain.Enums.SituacaoDaProvaNoEnem>.De(n.Situacao)))]);

    private static (CursoDoConflitoDto Curso, bool Pendente) MontarCurso(ConflitoDoRetornoDoInep conflito, Guid cursoId,
        LinhasQueConcorremNoCurso apuracao)
    {
        IReadOnlyList<LinhaNoCurso> linhas = apuracao.Apurar(conflito, cursoId);
        IndicacaoNoCurso indicacao = IndicacaoDaLinhaPorCurso.Indicar([.. linhas.Where(l => !l.Eliminada).Select(l => l.Valor)], apuracao.AreasDoDesempate);
        DecisaoVigenteDoConflito? decisao = conflito.Decisoes.FirstOrDefault(d => d.OfertaCursoId == cursoId);
        CursoDoConflitoDto curso = new(cursoId, [.. linhas.Select(static l => new ValorDaLinhaDoConflitoDto(l.Valor.NumeroDaLinha, l.Valor.ValorNaPrecisao))],
            indicacao.NumeroDaLinhaIndicada, CodigoComRotulo<MotivoDaIndicacaoDaNota>.De(indicacao.Motivo), indicacao.AreaQueDecidiu,
            decisao is null ? null : new(decisao.Id, decisao.NumeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm));
        return (curso, decisao is null && indicacao.Motivo != MotivoDaIndicacaoDaNota.NenhumaLinhaConcorre);
    }
}
