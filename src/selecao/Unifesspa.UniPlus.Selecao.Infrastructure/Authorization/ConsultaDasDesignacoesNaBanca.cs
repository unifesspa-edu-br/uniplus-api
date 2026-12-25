namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Consulta as designações e substituições registradas nas bancas. O lugar da banca é conferido na versão publicada que os
/// vínculos apontam; sem versão, na configuração em edição, pelas tabelas.
/// </summary>
public sealed class ConsultaDasDesignacoesNaBanca(UniPlusDbContext contexto, LugarDaBancaNaVersao lugares) : IDesignacaoDeBanca
{
    public Task<bool> TemDesignacaoVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return ExisteNoLugarAsync(processoId, banca,
            DesignacoesEmExercicio.Consultar(contexto, DesignacoesDaPessoa(emissor, contaId, processoId, banca), instante), cancellationToken);
    }

    public Task<bool> IntegraABancaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return ExisteNoLugarAsync(processoId, banca, DesignacoesDaPessoa(emissor, contaId, processoId, banca)
            .Where(DesignacaoNaBanca.VigenteNoInstante(instante)), cancellationToken);
    }

    public Task<bool> ExercePresidenciaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return ExisteNoLugarAsync(processoId, banca,
            DesignacoesEmExercicio.ConsultarNaPresidencia(contexto, DesignacoesDaPessoa(emissor, contaId, processoId, banca), instante), cancellationToken);
    }

    public Task<bool> ConduzOTrabalhoDaBancaAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return ExisteNoLugarAsync(processoId, banca,
            DesignacoesEmExercicio.ConsultarNaConducaoDoTrabalho(contexto, DesignacoesDaPessoa(emissor, contaId, processoId, banca), instante), cancellationToken);
    }

    private async Task<bool> ExisteNoLugarAsync(Guid processoId, VinculosDaBanca banca, IQueryable<DesignacaoNaBanca> designacoes,
        CancellationToken cancellationToken) =>
        await BancaNoLugarDaVersaoAsync(processoId, banca, cancellationToken).ConfigureAwait(false) &&
        await designacoes.AnyAsync(cancellationToken).ConfigureAwait(false);

    private async Task<bool> BancaNoLugarDaVersaoAsync(Guid processoId, VinculosDaBanca banca, CancellationToken cancellationToken) =>
        banca.VersaoConfiguracaoId is not { } versaoId ||
        await lugares.EstaNoLugarAsync(processoId, versaoId, banca, cancellationToken).ConfigureAwait(false);

    public Task<bool> ExisteDesignacaoVigenteAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(DesignacaoNaBanca.VigenteNoInstante(instante))
            .AnyAsync(designacao => designacao.BancaId == bancaId, cancellationToken);

    private IQueryable<DesignacaoNaBanca> DesignacoesDaPessoa(string emissor, string contaId, Guid processoId, VinculosDaBanca banca)
    {
        IQueryable<DesignacaoNaBanca> daPessoa = contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(designacao =>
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
