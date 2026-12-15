namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class InscricoesAindaSemLinhaDoEnemReader(UniPlusDbContext context) : IInscricoesAindaSemLinhaDoEnemReader
{
    public async Task<PaginaDeInscricoesAindaSemLinha> ListarAsync(
        PedidoDeInscricoesAindaSemLinha pedido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IQueryable<InscricaoRecord> inscricoes = InscricoesSemPresenca(pedido);
        int? total = pedido.IncluirTotal ? await inscricoes.CountAsync(cancellationToken).ConfigureAwait(false) : null;
        OrderedKeysetPage<InscricaoRecord> pagina = await CursorKeyset.ApplyAsync(
            inscricoes, CondicoesDoFiltro.Nenhuma, pedido.AfterSortKey, pedido.DepoisDoId,
            pedido.Limite, pedido.Direcao, cancellationToken).ConfigureAwait(false);
        return new PaginaDeInscricoesAindaSemLinha(
            [.. pagina.Items.Select(inscricao => inscricao.Id)], pagina.Previous, pagina.Next, total);
    }

    private IQueryable<InscricaoRecord> InscricoesSemPresenca(PedidoDeInscricoesAindaSemLinha pedido)
    {
        IQueryable<PresencaNoLote> presencas = VigenciaDasNotasDoEnem.PresencasDoEscopo(
            context, pedido.ProcessoSeletivoId, pedido.EtapaProcessoId, pedido.EdicaoCodigo);
        return InscritosDaEdicaoDoEnem.DaEdicao(context, pedido.ProcessoSeletivoId, pedido.EdicaoCodigo)
            .Where(inscricao => !presencas.Any(presenca => presenca.InscricaoId == inscricao.Id));
    }
}
