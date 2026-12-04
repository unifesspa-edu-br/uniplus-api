namespace Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Repositories;

using System.Globalization;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>
/// Repositório do Termo de Confidencialidade e Responsabilidade. A trava vem antes da leitura rastreada, que então enxerga o que a transação
/// anterior confirmou: em READ COMMITTED, quem esperou a trava relê a linha nova.
/// </summary>
public sealed class TermoDeConfidencialidadeRepository : ITermoDeConfidencialidadeRepository
{
    private const string TravaCompartilhada =
        $"SELECT 1 FROM {AutorizacaoContribuicao.NomeDoEsquema}.termos_de_responsabilidade WHERE id = {{0}} FOR SHARE";

    private const string TravaExclusiva =
        $"SELECT 1 FROM {AutorizacaoContribuicao.NomeDoEsquema}.termos_de_responsabilidade WHERE id = {{0}} FOR UPDATE";

    private readonly UniPlusDbContext _context;

    public TermoDeConfidencialidadeRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<VersaoDoTermoDeConfidencialidade?> ObterVigenteSobTravaCompartilhadaAsync(CancellationToken cancellationToken = default)
    {
        await TravarAsync(TravaCompartilhada, cancellationToken).ConfigureAwait(false);

        return await ObterVigenteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(TermoDeConfidencialidade Termo, VersaoDoTermoDeConfidencialidade? Vigente)> ObterParaPublicarAsync(CancellationToken cancellationToken = default)
    {
        await TravarAsync(TravaExclusiva, cancellationToken).ConfigureAwait(false);

        TermoDeConfidencialidade termo = await _context.TermosDeConfidencialidade
            .SingleAsync(t => t.Id == TermoDeConfidencialidade.RegistroUnicoId, cancellationToken)
            .ConfigureAwait(false);
        VersaoDoTermoDeConfidencialidade? vigente = termo.VersaoVigenteId is { } id
            ? await ObterVersaoAsync(id, cancellationToken).ConfigureAwait(false)
            : null;

        return (termo, vigente);
    }

    public async Task<VersaoDoTermoDeConfidencialidade?> ObterVigenteAsync(CancellationToken cancellationToken = default) =>
        await _context.VersoesDoTermo
            .AsNoTracking()
            .Where(v => _context.Set<TermoDeConfidencialidade>().Any(t => t.Id == TermoDeConfidencialidade.RegistroUnicoId && t.VersaoVigenteId == v.Id))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    private static readonly KeysetSort<VersaoDoTermoDeConfidencialidade> OrdemDasVersoes = new(
        [KeysetSortColumn<VersaoDoTermoDeConfidencialidade>.For("numero", v => v.Numero, v => v.Numero.ToString(CultureInfo.InvariantCulture))],
        static (partes, id) => new { Numero = NumeroDaChave(partes[0]), Id = id },
        CondicoesDoFiltro.Nenhuma);

    public async Task<VersaoDoTermoDeConfidencialidade?> ObterVersaoAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.VersoesDoTermo.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, cancellationToken).ConfigureAwait(false);

    // O número da versão é a ordem que a ADR promete; o Id (UUIDv7) só desempata, porque dois relógios ou o mesmo
    // milissegundo podem invertê-lo.
    public async Task<(IReadOnlyList<VersaoDoTermoDeConfidencialidade> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarVersoesAsync(
        string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction, CancellationToken cancellationToken = default)
    {
        OrderedKeysetPage<VersaoDoTermoDeConfidencialidade> page = await OrderedKeysetCursor
            .ApplyAsync(_context.VersoesDoTermo.AsNoTracking(), OrdemDasVersoes, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);

        return (page.Items, page.Previous, page.Next);
    }

    public async Task AdicionarAceiteAsync(AceiteDoTermoDeConfidencialidade aceite, CancellationToken cancellationToken = default) =>
        await _context.AceitesDoTermo.AddAsync(aceite, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<AceiteDoTermoDeConfidencialidade>> ListarAceitesDaConcessaoAsync(Guid concessaoId, CancellationToken cancellationToken = default) =>
        await _context.AceitesDoTermo.AsNoTracking()
            .Where(a => a.PedidoId == null && a.ConcessoesCobertas.Contains(concessaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task AdicionarVersaoAsync(VersaoDoTermoDeConfidencialidade versao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(versao);
        await _context.VersoesDoTermo.AddAsync(versao, cancellationToken).ConfigureAwait(false);
    }

    private static int NumeroDaChave(string chave) =>
        int.TryParse(chave, NumberStyles.None, CultureInfo.InvariantCulture, out int numero) ? numero : throw new CursorAnchorMismatchException();

    private Task<int> TravarAsync(string sql, CancellationToken cancellationToken) =>
        _context.Database.ExecuteSqlRawAsync(sql, [TermoDeConfidencialidade.RegistroUnicoId], cancellationToken);
}
