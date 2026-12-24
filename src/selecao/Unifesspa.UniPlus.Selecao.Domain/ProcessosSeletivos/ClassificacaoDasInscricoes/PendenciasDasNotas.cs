namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que falta resolver nas notas do ENEM para o processo poder ser classificado.</summary>
/// <param name="ConflitosSemDecisao">
/// Os cursos em que a banca ainda não decidiu qual das linhas divergentes do arquivo do INEP vale.
/// </param>
/// <param name="ConsultasIncompletas">A consulta ao INEP que alcança a inscrição ainda não foi gerada ou não foi toda respondida.</param>
/// <param name="NotasAusentes">O INEP devolveu resultado, mas não há nota no curso, como no curso trocado depois da importação.</param>
/// <param name="NotasDivergentes">A média gravada não é a das notas das áreas pelos pesos da versão vigente.</param>
/// <param name="CursosSemLinhaConcorrente">Os cursos em que o edital elimina todas as linhas divergentes do arquivo do INEP.</param>
public sealed record PendenciasDasNotas(
    IReadOnlyList<PendenciaNoCurso> ConflitosSemDecisao,
    IReadOnlyList<PendenciaNaEdicao> ConsultasIncompletas,
    IReadOnlyList<NotaAusente> NotasAusentes,
    IReadOnlyList<PendenciaNoCurso> NotasDivergentes,
    IReadOnlyList<PendenciaNoCurso> CursosSemLinhaConcorrente)
{
    /// <summary>Todas as pendências, cada uma com a causa dela.</summary>
    internal IEnumerable<PendenciaDaNota> Todas =>
    [
        .. NosCursos(CausaDaPendenciaDoCalculo.ConflitoDoInep, ConflitosSemDecisao),
        .. ConsultasIncompletas.Select(static item => new PendenciaDaNota(CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta, item.InscricaoId, null, item.Edicao)),
        .. NotasAusentes.Select(static item => new PendenciaDaNota(CausaDaPendenciaDoCalculo.NotaAusente, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao)),
        .. NosCursos(CausaDaPendenciaDoCalculo.NotaDivergente, NotasDivergentes),
        .. NosCursos(CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas, CursosSemLinhaConcorrente),
    ];

    public IEnumerable<Guid> Inscricoes => Todas.Select(static pendencia => pendencia.InscricaoId);

    private static IEnumerable<PendenciaDaNota> NosCursos(CausaDaPendenciaDoCalculo causa, IReadOnlyList<PendenciaNoCurso> pendencias) =>
        pendencias.Select(item => new PendenciaDaNota(causa, item.InscricaoId, item.OfertaCursoOrigemId, item.Edicao));
}

/// <summary>Pendência que alcança a inscrição na edição inteira: aparece uma vez, sem curso, e vale para todos os cursos dela.</summary>
public sealed record PendenciaNaEdicao(Guid InscricaoId, EdicaoDoEnemDaNota Edicao);

/// <summary>Pendência da inscrição em um curso, numa edição: a inscrição aparece uma vez para cada curso alcançado.</summary>
public sealed record PendenciaNoCurso(Guid InscricaoId, Guid OfertaCursoOrigemId, EdicaoDoEnemDaNota Edicao);

/// <param name="OfertaCursoOrigemId">Nula quando a pendência vale para todos os cursos da inscrição.</param>
/// <param name="Edicao">Nula quando a inscrição não tem nota do curso em edição alguma.</param>
internal sealed record PendenciaDaNota(CausaDaPendenciaDoCalculo Causa, Guid InscricaoId, Guid? OfertaCursoOrigemId, EdicaoDoEnemDaNota? Edicao);
