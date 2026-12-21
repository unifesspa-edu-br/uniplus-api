namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;
using DTOs.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public static class ConflitoDoRetornoDoInepMontador
{
    public static IReadOnlyList<ConflitoDoRetornoDoInepDto> Montar(IReadOnlyList<ConflitoDoRetornoDoInep> conflitos,
        ConfiguracaoPublicada configuracao, bool podeConsultarIdentificadores, Guid etapaId, int edicao, DadosDosCandidatosDoConflito dados, bool periodoDaFaseAberto)
    {
        ArgumentNullException.ThrowIfNull(conflitos);
        ArgumentNullException.ThrowIfNull(configuracao);
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaId, edicao);
        return [.. conflitos.Select(c => MontarConflito(apuracao.Completar(c), apuracao, podeConsultarIdentificadores, dados, periodoDaFaseAberto))
            .OrderByDescending(static c => c.Situacao.Pendente)];
    }

    private static ConflitoDoRetornoDoInepDto MontarConflito(ConflitoDoRetornoDoInep conflito,
        LinhasQueConcorremNoCurso apuracao, bool podeConsultarIdentificadores, DadosDosCandidatosDoConflito dados, bool periodoDaFaseAberto)
    {
        IReadOnlyList<OfertaEscolhidaDto> ofertas = dados.Ofertas.GetValueOrDefault(conflito.Inscricao.Id) ?? [];
        CursoDoConflitoDto[] cursos = [.. conflito.CursosAtuais.Select(c => MontarCurso(conflito, c, apuracao, ofertas, dados.Justificativas))];
        IdentificacaoDoInscrito? inscrito = podeConsultarIdentificadores ? dados.Identificacoes.GetValueOrDefault(conflito.Inscricao.Id) : null;
        return new(conflito.OcorrenciaId, conflito.LoteId, new(conflito.Inscricao.Id, conflito.Inscricao.NumeroDeInscricao,
            inscrito?.Nome, inscrito?.CpfMascarado), new(conflito.Vigente,
            apuracao.ConflitoPendente(conflito), periodoDaFaseAberto && conflito.Vigente),
            [.. conflito.Linhas.Select(l => MontarLinha(l, conflito.Linhas, podeConsultarIdentificadores))], cursos);
    }

    private static LinhaDoConflitoDto MontarLinha(LinhaDoConflito linha, IReadOnlyList<LinhaDoConflito> linhas, bool podeConsultar) =>
        new(linha.NumeroDaLinha, podeConsultar ? ItensDaInscricao.MascaraTotal : null,
            [.. linhas.Where(l => l.Id != linha.Id && string.Equals(l.NumeroDeInscricaoNoEnem, linha.NumeroDeInscricaoNoEnem, StringComparison.Ordinal))
                .Select(static l => l.NumeroDaLinha)],
            [.. linha.Notas.Select(static n => new NotaDoConflitoDto(n.AreaCodigo, n.Nota, CodigoComRotulo<Domain.Enums.SituacaoDaProvaNoEnem>.De(n.Situacao)))]);

    private static CursoDoConflitoDto MontarCurso(ConflitoDoRetornoDoInep conflito, Guid cursoId,
        LinhasQueConcorremNoCurso apuracao, IReadOnlyList<OfertaEscolhidaDto> ofertas, IReadOnlyDictionary<Guid, string> justificativas)
    {
        IReadOnlyList<LinhaNoCurso> linhas = apuracao.Apurar(conflito, cursoId);
        IndicacaoNoCurso indicacao = IndicacaoDaLinhaPorCurso.Indicar([.. linhas.Where(l => !l.Eliminada).Select(l => l.Valor)], apuracao.AreasDoDesempate);
        DecisaoVigenteDoConflito? decisao = conflito.Decisoes.FirstOrDefault(d => d.OfertaCursoId == cursoId);
        return new(ofertas.FirstOrDefault(o => o.Id == cursoId) ?? new(cursoId, null, ofertas.Count + 1), [.. linhas.Select(static l => new ValorDaLinhaDoConflitoDto(l.Valor.NumeroDaLinha, l.Valor.ValorNaPrecisao, l.Eliminada))],
            indicacao.NumeroDaLinhaIndicada, CodigoComRotulo<MotivoDaIndicacaoDaNota>.De(indicacao.Motivo), indicacao.AreaQueDecidiu,
            decisao is null ? null : new(decisao.Id, decisao.NumeroDaLinha, decisao.DecididoPorNome, decisao.DecididoEm, justificativas.GetValueOrDefault(decisao.Id)));
    }
}

