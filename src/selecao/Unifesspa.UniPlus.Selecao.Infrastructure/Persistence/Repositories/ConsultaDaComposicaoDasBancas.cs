namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Lê numa só consulta as marcas de cada designação das bancas pedidas e soma por banca. A regra de vigência vem
/// das expressões da própria designação; só são lidos o identificador da banca e o tipo da marca.
/// </summary>
public sealed class ConsultaDaComposicaoDasBancas(UniPlusDbContext contexto) : IConsultaDaComposicaoDasBancas
{
    private enum Marca { RegistradaVigenteOuFutura, Rascunho, TitularVigente, SuplenteVigente }

    private sealed class MarcaDaBanca
    {
        public Guid BancaId { get; init; }
        public Marca Marca { get; init; }
    }

    public async Task<IReadOnlyDictionary<Guid, ResumoDaComposicaoDaBanca>> ResumirAsync(
        IReadOnlyCollection<Guid> bancaIds, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bancaIds);
        if (bancaIds.Count == 0) { return new Dictionary<Guid, ResumoDaComposicaoDaBanca>(); }
        List<MarcaDaBanca> marcas = await Marcas([.. bancaIds], instante).ToListAsync(cancellationToken).ConfigureAwait(false);
        return marcas.GroupBy(marca => marca.BancaId).ToDictionary(grupo => grupo.Key, Resumir);
    }

    private static ResumoDaComposicaoDaBanca Resumir(IGrouping<Guid, MarcaDaBanca> marcas) => new(
        marcas.Any(marca => marca.Marca == Marca.RegistradaVigenteOuFutura),
        marcas.Any(marca => marca.Marca == Marca.Rascunho),
        marcas.Count(marca => marca.Marca == Marca.TitularVigente),
        marcas.Count(marca => marca.Marca == Marca.SuplenteVigente));

    private IQueryable<MarcaDaBanca> Marcas(List<Guid> bancaIds, DateTimeOffset instante)
    {
        IQueryable<DesignacaoNaBanca> designacoes = contexto.Set<DesignacaoNaBanca>().AsNoTracking()
            .Where(designacao => bancaIds.Contains(designacao.BancaId));
        return Marcar(designacoes.Where(DesignacaoNaBanca.RegistradaVigenteOuFutura(instante)), Marca.RegistradaVigenteOuFutura)
            .Concat(Marcar(designacoes.Where(DesignacaoNaBanca.EmMontagem), Marca.Rascunho))
            .Concat(MarcarVigentes(designacoes.Where(DesignacaoNaBanca.VigenteNoInstante(instante))));
    }

    private static IQueryable<MarcaDaBanca> Marcar(IQueryable<DesignacaoNaBanca> designacoes, Marca marca) =>
        designacoes.Select(designacao => new MarcaDaBanca { BancaId = designacao.BancaId, Marca = marca });

    private static IQueryable<MarcaDaBanca> MarcarVigentes(IQueryable<DesignacaoNaBanca> vigentes) =>
        vigentes.Select(designacao => new MarcaDaBanca
        {
            BancaId = designacao.BancaId,
            Marca = designacao.Titularidade == TitularidadeNaBanca.Titular ? Marca.TitularVigente : Marca.SuplenteVigente,
        });
}
