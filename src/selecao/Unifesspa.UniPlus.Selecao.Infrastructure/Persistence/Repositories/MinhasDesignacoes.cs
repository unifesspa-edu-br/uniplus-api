namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class MinhasDesignacoes(UniPlusDbContext contexto) : IMinhasDesignacoes
{
    public async Task<IReadOnlyList<MinhaDesignacaoLida>> ListarAsync(
        PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        IQueryable<DesignacaoNaBanca> designacoes = contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(d => d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId && d.DesignadaEm != null);
        IQueryable<DesignacaoNaBanca> vigentes = designacoes.Where(DesignacaoNaBanca.VigenteNoInstante(instante));
        IQueryable<SubstituicaoNaBanca> substituicoes = contexto.Set<SubstituicaoNaBanca>().AsNoTracking()
            .Where(SubstituicaoNaBanca.EmCursoNoInstante(instante));
        return await (from d in designacoes
                      join p in contexto.Set<PortariaDeDesignacao>().AsNoTracking() on d.PortariaId equals p.Id
                      select new MinhaDesignacaoLida(d.Id, p.ProcessoSeletivoId, d.BancaId, p.Numero, p.Data,
                          d.FuncaoNaBanca, d.Titularidade, d.VigenteDe, d.VigenteAte, d.RevogadaEm != null,
                          vigentes.Any(v => v.Id == d.Id), substituicoes.Any(s => s.DesignacaoSubstituidaId == d.Id),
                          substituicoes.Any(s => s.DesignacaoSubstitutaId == d.Id)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }
}
