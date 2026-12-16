namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

public sealed class AtoDoProcessoRepository : IAtoDoProcessoRepository
{
    private readonly UniPlusDbContext _context;

    public AtoDoProcessoRepository(UniPlusDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task AdicionarAsync(AtoDoProcesso ato, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ato);
        await _context.AtosDoProcesso.AddAsync(ato, cancellationToken).ConfigureAwait(false);
        RepetirProcessoEChamadaNasTabelasFilhas(ato);
    }

    private void RepetirProcessoEChamadaNasTabelasFilhas(AtoDoProcesso ato)
    {
        if (ato.PublicacaoComContexto?.Contexto is not { } contexto)
        {
            return;
        }

        _context.Entry(ato).Reference(a => a.PublicacaoComContexto).TargetEntry!.Property("ProcessoSeletivoId").CurrentValue = ato.ProcessoSeletivoId;
        foreach (PreliminarDoDefinitivo preliminar in _context.Entry(ato).Collection(a => a.PreliminaresDoDefinitivo).CurrentValue!)
        {
            _context.Entry(preliminar).Property("ProcessoSeletivoId").CurrentValue = ato.ProcessoSeletivoId;
            _context.Entry(preliminar).Property("ChamadaId").CurrentValue = contexto.ChamadaId;
        }
    }

    public async Task<AtoDoProcesso?> ObterParaMutacaoAsync(Guid atoId, CancellationToken cancellationToken = default)
    {
        return await _context.AtosDoProcesso
            .FirstOrDefaultAsync(a => a.Id == atoId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AtoDoProcesso?> ObterComAnexosAsync(Guid atoId, CancellationToken cancellationToken = default)
    {
        return await _context.AtosDoProcesso
            .AsNoTracking()
            .Include(a => a.Anexos)
            .FirstOrDefaultAsync(a => a.Id == atoId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AtoDoProcesso>> ListarDoProcessoAsync(
        Guid processoSeletivoId,
        CancellationToken cancellationToken = default)
    {
        return await _context.AtosDoProcesso
            .AsNoTracking()
            .Include(a => a.Anexos)
            .Where(a => a.ProcessoSeletivoId == processoSeletivoId)
            .OrderByDescending(a => a.PublicadoEm)
            .ThenByDescending(a => a.OrdemDeRegistro)
            .AsSplitQuery()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AtoDoProcesso>> ListarPublicacaoDaOcorrenciaAsync(
        Guid processoSeletivoId, IdentidadeDoItemDoEdital item, Guid chamadaId, Guid? bancaId, int ciclo,
        CancellationToken cancellationToken = default)
    {
        List<AtoDoProcesso> cadeia = [];
        HashSet<Guid> vistos = [];
        AtoDoProcesso? atual = await ObterOriginalDaOcorrenciaAsync(processoSeletivoId, item, chamadaId, bancaId, ciclo, cancellationToken).ConfigureAwait(false);
        while (atual is not null && vistos.Add(atual.Id))
        {
            cadeia.Add(atual);
            atual = await ObterCorrecaoDoAtoAsync(processoSeletivoId, atual.Id, cancellationToken).ConfigureAwait(false);
        }

        return cadeia;
    }

    private Task<AtoDoProcesso?> ObterOriginalDaOcorrenciaAsync(
        Guid processoSeletivoId, IdentidadeDoItemDoEdital item, Guid chamadaId, Guid? bancaId, int ciclo, CancellationToken cancellationToken) =>
        _context.AtosDoProcesso.AsNoTracking().Include(a => a.Anexos)
            .FirstOrDefaultAsync(a => a.ProcessoSeletivoId == processoSeletivoId && a.AtoCorrigidoId == null
                && a.PublicacaoComContexto != null && a.PublicacaoComContexto.Item == item
                && a.PublicacaoComContexto.Ciclo == ciclo && a.PublicacaoComContexto.Contexto!.ChamadaId == chamadaId
                && a.PublicacaoComContexto.Contexto.BancaId == bancaId, cancellationToken);

    private Task<AtoDoProcesso?> ObterCorrecaoDoAtoAsync(Guid processoSeletivoId, Guid atoId, CancellationToken cancellationToken) =>
        _context.AtosDoProcesso.AsNoTracking().Include(a => a.Anexos)
            .FirstOrDefaultAsync(a => a.ProcessoSeletivoId == processoSeletivoId && a.AtoCorrigidoId == atoId, cancellationToken);

    public async Task<Guid?> ObterProcessoDoAtoAsync(Guid atoId, CancellationToken cancellationToken = default)
    {
        return await _context.AtosDoProcesso
            .AsNoTracking()
            .Where(a => a.Id == atoId)
            .Select(a => (Guid?)a.ProcessoSeletivoId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> ListarCadeiaDeCorrecaoAsync(Guid atoId, CancellationToken cancellationToken = default)
    {
        List<Guid> cadeia = [];
        Guid? atual = atoId;
        while (atual is { } id
            && !cadeia.Contains(id)
            && await ObterEloDaCorrecaoAsync(id, cancellationToken).ConfigureAwait(false) is { } elo)
        {
            cadeia.Add(elo.Id);
            atual = elo.AtoCorrigidoId;
        }

        return cadeia;
    }

    public async Task<Guid?> ObterAtoQueCorrigeAsync(Guid atoCorrigidoId, CancellationToken cancellationToken = default)
    {
        return await _context.AtosDoProcesso
            .AsNoTracking()
            .Where(a => a.AtoCorrigidoId == atoCorrigidoId)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExisteItemDoEditalEntreAsync(IReadOnlyCollection<Guid> atoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(atoIds);

        Guid[] ids = [.. atoIds];

        return await _context.AtosDoProcesso
            .AsNoTracking()
            .AnyAsync(a => ids.Contains(a.Id) && (a.ItemDoEdital != null || a.PublicacaoComContexto != null), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> ListarTiposDosAtosAsync(
        IReadOnlyCollection<Guid> atoIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(atoIds);

        Guid[] ids = [.. atoIds];

        return await _context.AtosDoProcesso
            .AsNoTracking()
            .Where(a => ids.Contains(a.Id))
            .Select(a => a.TipoCodigo)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlySet<Guid>> ListarDocumentosJaUsadosAsync(
        Guid processoSeletivoId,
        IReadOnlyCollection<Guid> documentoIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documentoIds);

        Guid[] ids = [.. documentoIds];

        List<Guid> usados = await _context.AtosDoProcesso.AsNoTracking()
            .Where(a => a.ProcessoSeletivoId == processoSeletivoId)
            .DocumentosCitados().Where(id => ids.Contains(id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return usados.ToHashSet();
    }

    private Task<EloDaCorrecao?> ObterEloDaCorrecaoAsync(Guid atoId, CancellationToken cancellationToken) =>
        _context.AtosDoProcesso
            .AsNoTracking()
            .Where(a => a.Id == atoId)
            .Select(a => new EloDaCorrecao(a.Id, a.AtoCorrigidoId))
            .FirstOrDefaultAsync(cancellationToken);

    private sealed record EloDaCorrecao(Guid Id, Guid? AtoCorrigidoId);
}
