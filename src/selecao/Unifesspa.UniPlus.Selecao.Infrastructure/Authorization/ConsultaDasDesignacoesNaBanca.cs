namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Consulta as designações e substituições registradas nas bancas. O lugar da banca é conferido na versão publicada que os
/// vínculos apontam; sem versão, na configuração em edição, pelas tabelas.
/// </summary>
public sealed class ConsultaDasDesignacoesNaBanca(UniPlusDbContext contexto, LugarDaBancaNaVersao lugares) : IDesignacaoDeBanca
{
    public async Task<bool> TemDesignacaoVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);

        if (!await BancaNoLugarDaVersaoAsync(processoId, banca, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante);
        IQueryable<SubstituicaoNaBanca> emCurso = SubstituicoesEmCurso(instante);
        return await TitularesNaoSubstituidos(designacoes, emCurso).Concat(DesignacoesSubstitutas(designacoes, emCurso))
            .AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ExercePresidenciaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);

        if (!await BancaNoLugarDaVersaoAsync(processoId, banca, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante);
        IQueryable<SubstituicaoNaBanca> substituicoes = SubstituicoesEmCurso(instante);
        return await TitularesNaoSubstituidos(designacoes, substituicoes).Where(designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia)
            .Concat(VicePresidenciaSubstituindoAPresidencia(designacoes, substituicoes)).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ConduzOsTrabalhosAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);

        if (!await BancaNoLugarDaVersaoAsync(processoId, banca, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        IQueryable<DesignacaoNaBanca> designacoes = DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante);
        IQueryable<SubstituicaoNaBanca> substituicoes = SubstituicoesEmCurso(instante);
        return await TitularesNaoSubstituidos(designacoes, substituicoes).Where(designacao =>
                designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia || designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia)
            .Concat(VicePresidenciaSubstituindoAPresidencia(designacoes, substituicoes))
            .Concat(SuplentesDaVicePresidencia(designacoes, substituicoes)).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> BancaNoLugarDaVersaoAsync(Guid processoId, VinculosDaBanca banca, CancellationToken cancellationToken) =>
        banca.VersaoConfiguracaoId is not { } versaoId ||
        await lugares.EstaNoLugarAsync(processoId, versaoId, banca, cancellationToken).ConfigureAwait(false);

    private static IQueryable<DesignacaoNaBanca> DesignacoesTitulares(IQueryable<DesignacaoNaBanca> designacoes) =>
        designacoes.Where(designacao => designacao.Titularidade == TitularidadeNaBanca.Titular);

    private static IQueryable<DesignacaoNaBanca> DesignacoesSubstitutas(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        from designacao in designacoes
        join substituicao in substituicoes on new { designacao.BancaId, Id = designacao.Id }
            equals new { substituicao.BancaId, Id = substituicao.DesignacaoSubstitutaId }
        select designacao;

    private static IQueryable<DesignacaoNaBanca> TitularesNaoSubstituidos(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        DesignacoesTitulares(designacoes).Where(designacao => !substituicoes.Any(substituicao =>
            substituicao.BancaId == designacao.BancaId && substituicao.DesignacaoSubstituidaId == designacao.Id));

    private IQueryable<DesignacaoNaBanca> VicePresidenciaSubstituindoAPresidencia(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes) =>
        DesignacoesSubstitutas(DesignacoesTitulares(designacoes).Where(
            designacao => designacao.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia), SubstituicoesDe(FuncaoNaBanca.Presidencia, substituicoes));

    // Enquanto o vice substitui a presidência, é ele quem conduz, e não o suplente registrado para substituí-lo.
    private IQueryable<DesignacaoNaBanca> SuplentesDaVicePresidencia(IQueryable<DesignacaoNaBanca> designacoes,
        IQueryable<SubstituicaoNaBanca> substituicoes)
    {
        IQueryable<SubstituicaoNaBanca> daPresidencia = SubstituicoesDe(FuncaoNaBanca.Presidencia, substituicoes);
        return DesignacoesSubstitutas(designacoes, SubstituicoesDe(FuncaoNaBanca.VicePresidencia, substituicoes).Where(doVice =>
            !daPresidencia.Any(outra => outra.BancaId == doVice.BancaId && outra.DesignacaoSubstitutaId == doVice.DesignacaoSubstituidaId)));
    }

    private IQueryable<SubstituicaoNaBanca> SubstituicoesDe(FuncaoNaBanca funcao, IQueryable<SubstituicaoNaBanca> substituicoes) =>
        substituicoes.Where(substituicao => contexto.Set<DesignacaoNaBanca>().Any(substituida =>
            substituida.Id == substituicao.DesignacaoSubstituidaId && substituida.BancaId == substituicao.BancaId && substituida.FuncaoNaBanca == funcao));

    private IQueryable<SubstituicaoNaBanca> SubstituicoesEmCurso(DateTimeOffset instante) =>
        contexto.Set<SubstituicaoNaBanca>().AsNoTracking().Where(SubstituicaoNaBanca.EmCursoNoInstante(instante));

    public Task<bool> ExisteDesignacaoVigenteAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        DesignacoesVigentes(instante).AnyAsync(designacao => designacao.BancaId == bancaId, cancellationToken);

    private IQueryable<DesignacaoNaBanca> DesignacoesVigentes(DateTimeOffset instante) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(DesignacaoNaBanca.VigenteNoInstante(instante));

    private IQueryable<DesignacaoNaBanca> DesignacoesDaPessoa(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante)
    {
        IQueryable<DesignacaoNaBanca> daPessoa = DesignacoesVigentes(instante).Where(designacao =>
            designacao.BancaId == banca.BancaId && designacao.Pessoa.Emissor == emissor && designacao.Pessoa.ContaId == contaId &&
            contexto.Set<IdentidadeDaBanca>().Any(identidade => identidade.Id == designacao.BancaId &&
                identidade.ProcessoSeletivoId == processoId));
        return banca.VersaoConfiguracaoId is null ? NoLugarDaConfiguracaoEmEdicao(daPessoa, processoId, banca) : daPessoa;
    }

    private IQueryable<DesignacaoNaBanca> NoLugarDaConfiguracaoEmEdicao(
        IQueryable<DesignacaoNaBanca> designacoes, Guid processoId, VinculosDaBanca banca)
    {
        IQueryable<Guid> bancasNoLugar = BancasNoLugar.Consultar(contexto, processoId, banca);
        return designacoes.Where(designacao => bancasNoLugar.Contains(designacao.BancaId));
    }
}
