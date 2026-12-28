namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Junta às inscrições as notas do ENEM e aponta, de uma vez, todas as pendências que impedem a classificação. O conflito sem decisão e a
/// consulta incompleta dispensam as outras conferências só naquela inscrição e edição: o resto continua conferido.
/// </summary>
/// <remarks>Sem resultado no INEP não é pendência: a regra de falta do processo decide, no cálculo.</remarks>
internal static class ConferenciaDasNotasDoEnem
{
    /// <exception cref="InvalidOperationException">
    /// Falta a resposta do INEP de alguma edição indicada, ela não permite a conferência, ou há mais de uma nota no mesmo curso e edição.
    /// </exception>
    internal static ResultadoDaConferenciaDasNotas Conferir(
        IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes, NotasDoEnemLidas notas, EditalParaApuracaoDaNota edital)
    {
        ILookup<Guid, NotasDaInscricaoNaEdicao> porInscricao = Juntar(inscricoes, notas).ToLookup(static item => item.InscricaoId);
        PendenciasDasNotas pendencias = Pendencias([.. porInscricao.SelectMany(static itens => itens)
            .OrderBy(static item => item.Edicao.Ano).ThenBy(static item => item.InscricaoId)], edital);
        HashSet<Guid> comPendencia = [.. pendencias.Inscricoes];
        PessoaNoCalculo[] pessoas = [.. inscricoes.Where(inscricao => !comPendencia.Contains(inscricao.InscricaoId))
            .Select(inscricao => Montar(inscricao, porInscricao[inscricao.InscricaoId]))];
        ResultadoDaConferenciaDasNotas resultado = comPendencia.Count == 0 ? new NotasCompletas(pessoas) : new NotasComPendencias(pessoas, pendencias);
        return resultado with
        {
            SemResultadoEmNenhumaEdicao = inscricoes.Count(inscricao => porInscricao[inscricao.InscricaoId].All(static item => item.SemResultado)),
        };
    }

    private static IEnumerable<NotasDaInscricaoNaEdicao> Juntar(IReadOnlyList<DadosDaInscricaoNoCalculo> inscricoes, NotasDoEnemLidas notas)
    {
        ILookup<(Guid, int), AvaliacaoVigente> avaliacoes = notas.Avaliacoes.ToLookup(static nota => (nota.InscricaoId, nota.Edicao.Ano));
        Dictionary<(Guid, int), EvidenciaDoRetornoDoInep> retornos = notas.Evidencias
            .SelectMany(static item => item.Evidencias.Select(evidencia => (item.InscricaoId, Evidencia: evidencia)))
            .ToDictionary(static par => (par.InscricaoId, par.Evidencia.EdicaoDoExame), static par => par.Evidencia);
        ILookup<(Guid, int), Guid> semLinha = notas.CursosSemLinhaConcorrente.ToLookup(static item => (item.InscricaoId, item.Edicao.Ano), static item => item.OfertaCursoOrigemId);
        ILookup<(Guid, int), Guid> aguardando = notas.CursosAguardandoDecisao.ToLookup(static item => (item.InscricaoId, item.Edicao.Ano), static item => item.OfertaCursoOrigemId);
        return from inscricao in inscricoes
               from edicao in inscricao.Edicoes
               let chave = (inscricao.InscricaoId, edicao.Ano)
               select new NotasDaInscricaoNaEdicao(inscricao.InscricaoId, edicao,
                   retornos.TryGetValue(chave, out EvidenciaDoRetornoDoInep? retorno) ? retorno
                       : throw new InvalidOperationException($"Falta a resposta do INEP para a inscrição {inscricao.InscricaoId} na edição {edicao.Codigo}."),
                   inscricao.OfertasEscolhidas().ToDictionary(static oferta => oferta, oferta => avaliacoes[chave].SingleOrDefault(nota => nota.OfertaCursoId == oferta)), [.. semLinha[chave]], [.. aguardando[chave]]);
    }

    private static PendenciasDasNotas Pendencias(IReadOnlyList<NotasDaInscricaoNaEdicao> itens, EditalParaApuracaoDaNota edital) => new(
        [.. itens.SelectMany(static item => item.CursosEmConflito().Select(curso => new PendenciaNoCurso(item.InscricaoId, curso, item.Edicao)))],
        [.. itens.Where(static item => item.ConsultaIncompleta).Select(static item => new PendenciaNaEdicao(item.InscricaoId, item.Edicao))],
        [.. itens.SelectMany(static item => item.CursosSemNota().Select(curso => new NotaAusente(item.InscricaoId, curso, item.Edicao)))],
        [.. itens.SelectMany(item => item.CursosComNotaDivergente(edital).Select(curso => new PendenciaNoCurso(item.InscricaoId, curso, item.Edicao)))],
        [.. itens.SelectMany(static item => item.CursosSemLinhaConcorrente().Select(curso => new PendenciaNoCurso(item.InscricaoId, curso, item.Edicao)))]);

    private static PessoaNoCalculo Montar(DadosDaInscricaoNoCalculo inscricao, IEnumerable<NotasDaInscricaoNaEdicao> edicoes) => new(inscricao,
        inscricao.OfertasEscolhidas().ToDictionary(static oferta => oferta,
            oferta => (IReadOnlyList<EdicaoDoEnemNaOferta>)[.. edicoes.Select(item => item.Na(oferta))]));
}
