namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class TrabalhoDasBancasReader(UniPlusDbContext contexto) : ITrabalhoDasBancasReader
{
    public async Task<TrabalhoDasBancas> ObterAsync(PedidoDoTrabalhoDasBancas pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        int? minutos = await MinutosEmVigorAsync(pedido, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, PeriodoDeTrabalho> periodos = await PeriodosAsync(pedido, cancellationToken).ConfigureAwait(false);

        return new(
            minutos is { } informados ? TimeSpan.FromMinutes(informados) : null,
            pedido.BancaIds.Distinct().ToDictionary(static banca => banca, banca => (IReadOnlyList<PeriodoDeTrabalho>)[.. periodos[banca]]));
    }

    private Task<int?> MinutosEmVigorAsync(PedidoDoTrabalhoDasBancas pedido, CancellationToken cancellationToken) =>
        contexto.DefinicoesDosParametrosDaEntrevista.AsNoTracking()
            .Where(definicao => definicao.ProcessoSeletivoId == pedido.ProcessoSeletivoId && definicao.BancaId == pedido.PrimeiraBancaDaAnaliseId)
            .OrderByDescending(definicao => definicao.Numero)
            .Select(definicao => (int?)definicao.DuracaoEmMinutos)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<ILookup<Guid, PeriodoDeTrabalho>> PeriodosAsync(PedidoDoTrabalhoDasBancas pedido, CancellationToken cancellationToken)
    {
        IQueryable<CadastroDaBanca> doProcesso = contexto.CadastrosDasBancas
            .Where(cadastro => cadastro.ProcessoSeletivoId == pedido.ProcessoSeletivoId && pedido.BancaIds.Contains(cadastro.Id));
        List<PeriodoDeTrabalhoDaBanca> periodos = await contexto.PeriodosDeTrabalhoDasBancas.AsNoTracking()
            .Where(periodo => doProcesso.Any(cadastro => cadastro.Id == periodo.BancaId) && periodo.NumeroDaChamada == pedido.NumeroDaChamada)
            .OrderBy(periodo => periodo.IniciaEm)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return periodos.ToLookup(static periodo => periodo.BancaId, static periodo => new PeriodoDeTrabalho(periodo.IniciaEm, periodo.TerminaEm));
    }
}
