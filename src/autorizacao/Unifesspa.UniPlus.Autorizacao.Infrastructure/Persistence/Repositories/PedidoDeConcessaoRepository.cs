namespace Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>Repositório dos pedidos de concessão, de seus anexos e dos acessos a eles.</summary>
public sealed class PedidoDeConcessaoRepository : IPedidoDeConcessaoRepository
{
    private readonly UniPlusDbContext _context;

    public PedidoDeConcessaoRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<PedidoDeConcessao?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.Pedidos.FirstOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PedidoDeConcessao>> ObterTodosAsync(CancellationToken cancellationToken = default) =>
        await _context.Pedidos.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task AdicionarAsync(PedidoDeConcessao entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        await _context.Pedidos.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public void Atualizar(PedidoDeConcessao entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        // Só a linha do pedido, e não o grafo: as decisões e os anexos novos são acrescentados, e marcá-los como
        // alterados falharia a gravação. A linha marcada entra no UPDATE com o xmin lido, o que serializa quem altera
        // o pedido (anexo, aprovação, cancelamento) contra quem o decide.
        _context.Entry(entity).State = EntityState.Modified;
    }

    public void Remover(PedidoDeConcessao entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        // O pedido é registro de auditoria: encerra-se por estado, nunca se exclui.
        throw new NotSupportedException("Pedido de concessão não é removido — ele se encerra por aprovação, recusa ou cancelamento.");
    }

    public async Task<bool> ExisteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.Pedidos.AsNoTracking().AnyAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);

    public async Task<PedidoDeConcessao?> ObterParaAlterarAsync(Guid id, CancellationToken cancellationToken = default) =>
        await ComDecisoesEmOrdem(_context.Pedidos)
            .Include(p => p.Anexos)
            .Include(p => p.TrocasDeVersao)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            .ConfigureAwait(false);

    public async Task<Guid?> ObterPerfilIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.Pedidos
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => (Guid?)p.PerfilId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<PedidoDeConcessao>> ListarAtivosDoPerfilParaAlterarAsync(
        Guid perfilId, CancellationToken cancellationToken = default) =>
        await ComDecisoesEmOrdem(_context.Pedidos)
            .Include(p => p.TrocasDeVersao)
            .AsSplitQuery()
            .Where(p => p.PerfilId == perfilId && AndamentoDoPedido.SituacoesAtivas.Contains(p.Andamento.Situacao))
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> ExisteAtivoIgualAsync(string email, Guid perfilId, Guid? unidadeId, CancellationToken cancellationToken = default) =>
        await _context.Pedidos
            .AsNoTracking()
            .AnyAsync(
                p => p.BeneficiarioEmail == email
                    && p.PerfilId == perfilId
                    && p.UnidadeId == unidadeId
                    && AndamentoDoPedido.SituacoesAtivas.Contains(p.Andamento.Situacao),
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<PedidoDeConcessao?> ObterParaLeituraAsync(Guid id, CancellationToken cancellationToken = default) =>
        await ComDecisoesEmOrdem(_context.Pedidos.AsNoTracking())
            .Include(p => p.Anexos)
            .Include(p => p.TrocasDeVersao)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            .ConfigureAwait(false);

    public async Task<AnexoDoPedido?> ObterAnexoAsync(Guid anexoId, CancellationToken cancellationToken = default) =>
        await _context.AnexosDosPedidos.FirstOrDefaultAsync(a => a.Id == anexoId, cancellationToken).ConfigureAwait(false);

    public async Task AdicionarLeituraAsync(LeituraDoAnexoDoPedido leitura, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(leitura);
        await _context.LeiturasDosAnexos.AddAsync(leitura, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LeituraDoAnexoDoPedido>> ListarLeiturasAsync(Guid pedidoId, CancellationToken cancellationToken = default) =>
        await _context.LeiturasDosAnexos
            .AsNoTracking()
            .Where(l => l.PedidoId == pedidoId)
            .OrderBy(l => l.Instante)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<(IReadOnlyList<PedidoComPerfil> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        FiltroDePedidos filtro,
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        IQueryable<PedidoDeConcessao> consulta = FiltrarPorSituacao(FiltrarPorFila(_context.Pedidos.AsNoTracking(), filtro), filtro.Situacao);
        OrderedKeysetPage<PedidoDeConcessao> page = await OrderedKeysetCursor
            .ApplyAsync(consulta, OrdenacaoDosPedidos.Montar(filtro), afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return (await ComPerfilAsync(page.Items, cancellationToken).ConfigureAwait(false), page.Previous, page.Next);
    }

    public async Task<long> ContarAsync(FiltroDePedidos filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        return await FiltrarPorSituacao(FiltrarPorFila(_context.Pedidos.AsNoTracking(), filtro), filtro.Situacao)
            .LongCountAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static IQueryable<PedidoDeConcessao> FiltrarPorFila(IQueryable<PedidoDeConcessao> consulta, FiltroDePedidos filtro)
    {
        return filtro.Fila switch
        {
            FilaDePedidos.Gestor => consulta.Where(p => p.Andamento.Situacao == SituacaoDoPedido.AguardandoGestor),
            FilaDePedidos.ProtecaoDeDados => consulta.Where(p => p.Andamento.Situacao == SituacaoDoPedido.AguardandoProtecaoDeDados),
            FilaDePedidos.Todos => consulta,
            _ => consulta.Where(EnvolvendoAPessoa(filtro)),
        };
    }

    // Solicitante, beneficiário identificado ou, sem identificação, o beneficiário que tem o e-mail verificado da pessoa.
    private static Expression<Func<PedidoDeConcessao, bool>> EnvolvendoAPessoa(FiltroDePedidos filtro)
    {
        string emissor = filtro.Pessoa.Emissor;
        string contaId = filtro.Pessoa.ContaId;
        string? email = filtro.EmailVerificado;

        return p => (p.Solicitante.Emissor == emissor && p.Solicitante.ContaId == contaId)
            || (p.Beneficiario.Emissor == emissor && p.Beneficiario.ContaId == contaId)
            || (p.Beneficiario.ContaId == null && email != null && p.BeneficiarioEmail == email);
    }

    private static IQueryable<PedidoDeConcessao> FiltrarPorSituacao(IQueryable<PedidoDeConcessao> consulta, SituacaoDoPedido? situacao) =>
        situacao is { } escolhida ? consulta.Where(p => p.Andamento.Situacao == escolhida) : consulta;

    private async Task<IReadOnlyList<PedidoComPerfil>> ComPerfilAsync(
        IReadOnlyList<PedidoDeConcessao> pedidos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, NomeDoPerfil> nomes = await NomesDosPerfisAsync(pedidos, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, int> numeros = await NumerosDasVersoesAsync(pedidos, cancellationToken).ConfigureAwait(false);

        return
        [
            .. pedidos.Select(p => new PedidoComPerfil(p, nomes[p.PerfilId], p.VersaoId is { } v ? numeros[v] : null) { Id = p.Id }),
        ];
    }

    private async Task<Dictionary<Guid, NomeDoPerfil>> NomesDosPerfisAsync(IReadOnlyList<PedidoDeConcessao> pedidos, CancellationToken cancellationToken)
    {
        Guid[] perfilIds = [.. pedidos.Select(p => p.PerfilId).Distinct()];

        return await _context.Perfis.AsNoTracking()
            .Where(perfil => perfilIds.Contains(perfil.Id))
            .ToDictionaryAsync(perfil => perfil.Id, perfil => NomeDoPerfil.Reidratar(perfil.Nome), cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Dictionary<Guid, int>> NumerosDasVersoesAsync(IReadOnlyList<PedidoDeConcessao> pedidos, CancellationToken cancellationToken)
    {
        Guid[] versaoIds = [.. pedidos.Select(p => p.VersaoId).OfType<Guid>().Distinct()];

        return await _context.VersoesDosPerfis.AsNoTracking()
            .Where(versao => versaoIds.Contains(versao.Id))
            .ToDictionaryAsync(versao => versao.Id, versao => versao.Numero, cancellationToken)
            .ConfigureAwait(false);
    }

    // As decisões vêm na ordem do registro: o instante e, no mesmo instante, a ordem em que o banco as numerou.
    private static IIncludableQueryable<PedidoDeConcessao, IEnumerable<DecisaoDoPedido>> ComDecisoesEmOrdem(
        IQueryable<PedidoDeConcessao> pedidos) =>
        pedidos.Include(p => p.Decisoes.OrderBy(d => d.Instante).ThenBy(d => d.OrdemDeRegistro));
}
