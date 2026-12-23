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
        IQueryable<DesignacaoNaBanca> designacoes = contexto.Set<DesignacaoNaBanca>().AsNoTracking();
        IQueryable<DesignacaoNaBanca> daPessoa = designacoes.Where(designacao => designacao.BancaId == bancaId &&
            designacao.Pessoa.Emissor == pessoa.Emissor && designacao.Pessoa.ContaId == pessoa.ContaId);
        // O titular que também substitui outro aparece duas vezes entre as designações em exercício; pelo identificador, conta uma só.
        IQueryable<Guid> emExercicio = DesignacoesEmExercicio.Consultar(contexto, daPessoa, instante).Select(designacao => designacao.Id);
        return designacoes.SingleOrDefaultAsync(designacao => emExercicio.Contains(designacao.Id), cancellationToken);
    }
}
