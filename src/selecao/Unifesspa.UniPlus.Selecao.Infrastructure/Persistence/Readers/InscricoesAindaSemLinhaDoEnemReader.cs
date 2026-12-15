namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class InscricoesAindaSemLinhaDoEnemReader(UniPlusDbContext context) : IInscricoesAindaSemLinhaDoEnemReader
{
    public async Task<PaginaDeInscricoesAindaSemLinha> ListarAsync(
        PedidoDeInscricoesAindaSemLinha pedido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IQueryable<Guid> inscricoes = InscricoesSemPresenca(pedido);
        int? total = pedido.IncluirTotal ? await inscricoes.CountAsync(cancellationToken).ConfigureAwait(false) : null;
        bool anterior = pedido.Direcao == PaginationDirection.Prev && pedido.DepoisDoId is not null;
        List<Guid> ids = await BuscarPaginaAsync(inscricoes, pedido, anterior, cancellationToken).ConfigureAwait(false);
        return MontarPagina(ids, pedido, anterior, total);
    }

    private IQueryable<Guid> InscricoesSemPresenca(PedidoDeInscricoesAindaSemLinha pedido)
    {
        IQueryable<PresencaNoLote> presencas = VigenciaDasNotasDoEnem.PresencasDoEscopo(
            context, pedido.ProcessoSeletivoId, pedido.EtapaProcessoId, pedido.EdicaoCodigo);
        return InscritosDaEdicaoDoEnem.DaEdicao(context, pedido.ProcessoSeletivoId, pedido.EdicaoCodigo)
            .Where(inscricao => !presencas.Any(presenca => presenca.InscricaoId == inscricao.Id)).Select(inscricao => inscricao.Id);
    }

    private static async Task<List<Guid>> BuscarPaginaAsync(IQueryable<Guid> inscricoes,
        PedidoDeInscricoesAindaSemLinha pedido, bool anterior, CancellationToken cancellationToken)
    {
        if (pedido.DepoisDoId is { } id)
        {
            inscricoes = anterior ? inscricoes.Where(i => i.CompareTo(id) < 0) : inscricoes.Where(i => i.CompareTo(id) > 0);
        }
        return await (anterior ? inscricoes.OrderByDescending(i => i) : inscricoes.OrderBy(i => i))
            .Take(pedido.Limite + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private static PaginaDeInscricoesAindaSemLinha MontarPagina(
        List<Guid> ids, PedidoDeInscricoesAindaSemLinha pedido, bool anterior, int? total)
    {
        bool excedeu = ids.Count > pedido.Limite;
        if (excedeu)
        {
            ids.RemoveAt(ids.Count - 1);
        }
        if (anterior)
        {
            ids.Reverse();
        }
        return new PaginaDeInscricoesAindaSemLinha(ids, anterior ? excedeu : pedido.DepoisDoId is not null,
            anterior ? pedido.DepoisDoId is not null : excedeu, total);
    }
}
