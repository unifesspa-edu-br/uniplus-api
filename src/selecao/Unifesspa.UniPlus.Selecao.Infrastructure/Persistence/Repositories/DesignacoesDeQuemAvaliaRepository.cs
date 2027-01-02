namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

internal sealed class DesignacoesDeQuemAvaliaRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes)
    : IDesignacoesDeQuemAvaliaRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public Task TravarDaPessoaAsync(Guid bancaId, PessoaDaBanca pessoa, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.DesignacoesDaPessoaNaBanca, bancaId, pessoa, cancellationToken);

    public Task TravarAsync(Guid designacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.DesignacaoDaBanca, designacaoId, bancaId, cancellationToken);

    public Task<DesignacaoNaBanca?> ObterDaBancaAsync(Guid designacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .SingleOrDefaultAsync(designacao => designacao.Id == designacaoId && designacao.BancaId == bancaId, cancellationToken);

    public Task<DesignacaoNaBanca?> ObterEmExercicioAsync(Guid bancaId, PessoaDaBanca pessoa, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return EmExercicio(DaBanca(bancaId).Where(designacao =>
            designacao.Pessoa.Emissor == pessoa.Emissor && designacao.Pessoa.ContaId == pessoa.ContaId), instante).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DesignacaoNaBanca>> ListarEmExercicioAsync(
        IReadOnlyCollection<Guid> bancas, DateTimeOffset instante, CancellationToken cancellationToken) =>
        await EmExercicio(contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(designacao => bancas.Contains(designacao.BancaId)), instante)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<DesignacaoNaBanca>> ListarNaConducaoDoTrabalhoAsync(
        Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IQueryable<Guid> conduzem = DesignacoesEmExercicio.ConsultarNaConducaoDoTrabalho(contexto, DaBanca(bancaId), instante)
            .Select(designacao => designacao.Id);
        return await DaBanca(bancaId).Where(designacao => conduzem.Contains(designacao.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<Guid, string?>> ObterNomesAsync(
        IReadOnlyCollection<Guid> designacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await DaBanca(bancaId).Where(designacao => designacaoIds.Contains(designacao.Id))
            .Select(designacao => new { designacao.Id, designacao.Pessoa.Nome })
            .ToDictionaryAsync(designacao => designacao.Id, designacao => designacao.Nome, cancellationToken).ConfigureAwait(false);

    private IQueryable<DesignacaoNaBanca> DaBanca(Guid bancaId) =>
        contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(designacao => designacao.BancaId == bancaId);

    // O titular que também substitui outro aparece duas vezes entre as designações em exercício; pelo identificador, conta uma só.
    private IQueryable<DesignacaoNaBanca> EmExercicio(IQueryable<DesignacaoNaBanca> designacoes, DateTimeOffset instante)
    {
        IQueryable<Guid> emExercicio = DesignacoesEmExercicio.Consultar(contexto, designacoes, instante).Select(designacao => designacao.Id);
        return contexto.Set<DesignacaoNaBanca>().AsNoTracking().Where(designacao => emExercicio.Contains(designacao.Id));
    }
}
