namespace Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Consulta as designações e substituições registradas nas bancas.</summary>
public sealed class ConsultaDasDesignacoesNaBanca(UniPlusDbContext contexto) : IDesignacaoDeBanca
{
    public Task<bool> TemDesignacaoVigenteAsync(string emissor, string contaId, Guid processoId,
        VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken) =>
        DesignacoesDaPessoa(emissor, contaId, processoId, banca, instante).AnyAsync(cancellationToken);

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
