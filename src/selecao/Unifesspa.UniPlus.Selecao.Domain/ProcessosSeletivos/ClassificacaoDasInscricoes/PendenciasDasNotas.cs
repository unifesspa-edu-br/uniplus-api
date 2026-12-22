namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que falta resolver nas notas do ENEM para o processo poder ser classificado.</summary>
/// <param name="ConflitosSemDecisao">Linhas divergentes no arquivo do INEP sobre as quais a banca ainda não decidiu.</param>
/// <param name="ConsultasIncompletas">A consulta ao INEP que alcança a inscrição ainda não foi gerada ou não foi toda respondida.</param>
/// <param name="NotasAusentes">O INEP devolveu resultado, mas não há nota no curso, como no curso trocado depois da importação.</param>
/// <param name="NotasDivergentes">A média gravada não é a das notas das áreas pelos pesos da versão vigente.</param>
public sealed record PendenciasDasNotas(
    IReadOnlyList<PendenciaNaEdicao> ConflitosSemDecisao,
    IReadOnlyList<PendenciaNaEdicao> ConsultasIncompletas,
    IReadOnlyList<NotaAusente> NotasAusentes,
    IReadOnlyList<NotaDivergenteDosPesos> NotasDivergentes)
{
    public IEnumerable<Guid> Inscricoes =>
        ConflitosSemDecisao.Concat(ConsultasIncompletas).Select(static pendencia => pendencia.InscricaoId)
            .Concat(NotasAusentes.Select(static nota => nota.InscricaoId))
            .Concat(NotasDivergentes.Select(static nota => nota.InscricaoId));
}

/// <summary>A inscrição aparece uma vez por edição, mesmo que a pendência alcance os dois cursos dela.</summary>
public sealed record PendenciaNaEdicao(Guid InscricaoId, EdicaoDoEnemDaNota Edicao);

public sealed record NotaDivergenteDosPesos(Guid InscricaoId, Guid OfertaCursoOrigemId, EdicaoDoEnemDaNota Edicao);
