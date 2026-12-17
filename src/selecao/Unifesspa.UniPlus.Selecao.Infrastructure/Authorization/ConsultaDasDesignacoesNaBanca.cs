namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Consulta as designações e substituições registradas nas bancas.</summary>
public sealed class ConsultaDasDesignacoesNaBanca(UniPlusDbContext contexto) : IDesignacaoDeBanca
{
    public Task<bool> TemDesignacaoVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante);
        IQueryable<DesignacaoNaBanca> substitutas = DesignacoesSubstitutas(designacoes, SubstituicoesEmCurso(instante));
        return DesignacoesTitulares(designacoes).Concat(substitutas).AnyAsync(cancellationToken);
    }

    public Task<bool> TemDesignacaoDePresidenciaVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) =>
        PresidenciasTitulares(DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante)).AnyAsync(cancellationToken);

    public Task<bool> ExercePresidenciaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante);
        IQueryable<SubstituicaoNaBanca> substituicoes = SubstituicoesEmCurso(instante);
        return PresidenciaNaoSubstituida(designacoes, substituicoes)
            .Concat(VicePresidenciaSubstituindoAPresidencia(designacoes, substituicoes)).AnyAsync(cancellationToken);
    }

    private static IQueryable<DesignacaoNaBanca> DesignacoesTitulares(IQueryable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(designacao => designacao.Titularidade == TitularidadeNaBanca.Titular);

    private static IQueryable<DesignacaoNaBanca> PresidenciasTitulares(IQueryable<DesignacaoNaBanca> designacoes) =>
        DesignacoesTitulares(designacoes).Where(designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia);

    private static IQueryable<DesignacaoNaBanca> DesignacoesSubstitutas(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        from designacao in designacoes
        join substituicao in substituicoes on new { designacao.BancaId, Id = designacao.Id }
            equals new { substituicao.BancaId, Id = substituicao.DesignacaoSubstitutaId }
        select designacao;

    private static IQueryable<DesignacaoNaBanca> PresidenciaNaoSubstituida(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        PresidenciasTitulares(designacoes).Where(designacao => !substituicoes.Any(substituicao =>
            substituicao.BancaId == designacao.BancaId && substituicao.DesignacaoSubstituidaId == designacao.Id));

    private IQueryable<DesignacaoNaBanca> VicePresidenciaSubstituindoAPresidencia(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes)
    {
        IQueryable<SubstituicaoNaBanca> substituicoesDaPresidencia = substituicoes.Where(substituicao =>
            contexto.Set<DesignacaoNaBanca>().Any(presidencia => presidencia.Id == substituicao.DesignacaoSubstituidaId &&
                presidencia.BancaId == substituicao.BancaId && presidencia.FuncaoNaBanca == FuncaoNaBanca.Presidencia));
        return DesignacoesSubstitutas(DesignacoesTitulares(designacoes).Where(
            designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia), substituicoesDaPresidencia);
    }

    private IQueryable<SubstituicaoNaBanca> SubstituicoesEmCurso(DateTimeOffset instante) =>
        contexto.Set<SubstituicaoNaBanca>().AsNoTracking().Where(SubstituicaoNaBanca.EmCursoNoInstante(instante));

    public Task<bool> ExisteDesignacaoVigenteAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        DesignacoesVigentes(instante).AnyAsync(designacao => designacao.BancaId == bancaId, cancellationToken);

    private IQueryable<DesignacaoNaBanca> DesignacoesVigentes(DateTimeOffset instante) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(DesignacaoNaBanca.VigenteNoInstante(instante));

    private IQueryable<DesignacaoNaBanca> DesignacoesDaPessoa(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante)
    {
        IQueryable<Guid> bancasNoLugar = BancasNoLugar.Consultar(contexto, processoId, banca);
        return DesignacoesVigentes(instante).Where(designacao => designacao.BancaId == banca.BancaId &&
            designacao.Pessoa.Emissor == emissor && designacao.Pessoa.ContaId == contaId &&
            contexto.Set<IdentidadeDaBanca>().Any(identidade => identidade.Id == designacao.BancaId &&
                identidade.ProcessoSeletivoId == processoId) && bancasNoLugar.Contains(designacao.BancaId));
    }

}
