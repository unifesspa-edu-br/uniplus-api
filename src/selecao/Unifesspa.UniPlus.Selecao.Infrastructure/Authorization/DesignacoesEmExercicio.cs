namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Quais designações atuam na banca num instante: a do titular vigente que não está substituído e a vigente de quem o substitui.
/// Durante a substituição, em qualquer função, só quem substitui está em exercício.
/// </summary>
/// <remarks>
/// Quem chama escolhe as designações a conferir (as de uma pessoa, uma designação, as de uma banca); a vigência e a substituição se
/// conferem aqui. O titular que também substitui outro aparece duas vezes no resultado: serve para perguntar se existe, não para contar.
/// </remarks>
internal static class DesignacoesEmExercicio
{
    public static IQueryable<DesignacaoNaBanca> Consultar(UniPlusDbContext contexto, IQueryable<DesignacaoNaBanca> designacoes,
        DateTimeOffset instante)
    {
        IQueryable<DesignacaoNaBanca> vigentes = Vigentes(designacoes, instante);
        IQueryable<SubstituicaoNaBanca> emCurso = SubstituicoesEmCurso(contexto, instante);
        return TitularesNaoSubstituidos(vigentes, emCurso).Concat(Substitutas(vigentes, emCurso));
    }

    /// <summary>A presidência titular que não está substituída e a vice-presidência enquanto substitui a presidência.</summary>
    public static IQueryable<DesignacaoNaBanca> ConsultarNaPresidencia(UniPlusDbContext contexto,
        IQueryable<DesignacaoNaBanca> designacoes, DateTimeOffset instante)
    {
        IQueryable<DesignacaoNaBanca> vigentes = Vigentes(designacoes, instante);
        IQueryable<SubstituicaoNaBanca> emCurso = SubstituicoesEmCurso(contexto, instante);
        return TitularesNaoSubstituidos(vigentes, emCurso).Where(designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia)
            .Concat(Substitutas(Titulares(vigentes).Where(designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia),
                SubstituicoesDaPresidencia(contexto, emCurso)));
    }

    /// <summary>
    /// A presidência e a vice-presidência titulares que não estão substituídas e quem substitui uma delas. Fora da substituição, as duas
    /// conduzem ao mesmo tempo. Vale só para o trabalho da banca, não para publicar o resultado nem para os atos do INEP.
    /// </summary>
    public static IQueryable<DesignacaoNaBanca> ConsultarNaConducaoDoTrabalho(UniPlusDbContext contexto,
        IQueryable<DesignacaoNaBanca> designacoes, DateTimeOffset instante)
    {
        IQueryable<DesignacaoNaBanca> vigentes = Vigentes(designacoes, instante);
        IQueryable<SubstituicaoNaBanca> emCurso = SubstituicoesEmCurso(contexto, instante);
        return TitularesNaoSubstituidos(vigentes, emCurso).Where(designacao =>
                designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia || designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia)
            .Concat(Substitutas(vigentes, SubstituicoesDeQuemConduz(contexto, emCurso)));
    }

    private static IQueryable<DesignacaoNaBanca> Vigentes(IQueryable<DesignacaoNaBanca> designacoes, DateTimeOffset instante) =>
        designacoes.Where(DesignacaoNaBanca.VigenteNoInstante(instante));

    private static IQueryable<DesignacaoNaBanca> Titulares(IQueryable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(designacao => designacao.Titularidade == TitularidadeNaBanca.Titular);

    private static IQueryable<DesignacaoNaBanca> TitularesNaoSubstituidos(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        Titulares(designacoes).Where(designacao => !substituicoes.Any(substituicao =>
            substituicao.BancaId == designacao.BancaId && substituicao.DesignacaoSubstituidaId == designacao.Id));

    private static IQueryable<DesignacaoNaBanca> Substitutas(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        from designacao in designacoes
        join substituicao in substituicoes on new { designacao.BancaId, Id = designacao.Id }
            equals new { substituicao.BancaId, Id = substituicao.DesignacaoSubstitutaId }
        select designacao;

    private static IQueryable<SubstituicaoNaBanca> SubstituicoesEmCurso(UniPlusDbContext contexto, DateTimeOffset instante) =>
        contexto.Set<SubstituicaoNaBanca>().AsNoTracking().Where(SubstituicaoNaBanca.EmCursoNoInstante(instante));

    private static IQueryable<SubstituicaoNaBanca> SubstituicoesDaPresidencia(UniPlusDbContext contexto,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        substituicoes.Where(substituicao => contexto.Set<DesignacaoNaBanca>().Any(presidencia =>
            presidencia.Id == substituicao.DesignacaoSubstituidaId && presidencia.BancaId == substituicao.BancaId &&
            presidencia.FuncaoNaBanca == FuncaoNaBanca.Presidencia));

    private static IQueryable<SubstituicaoNaBanca> SubstituicoesDeQuemConduz(UniPlusDbContext contexto,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        substituicoes.Where(substituicao => contexto.Set<DesignacaoNaBanca>().Any(substituida =>
            substituida.Id == substituicao.DesignacaoSubstituidaId && substituida.BancaId == substituicao.BancaId &&
            (substituida.FuncaoNaBanca == FuncaoNaBanca.Presidencia || substituida.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia)));
}
