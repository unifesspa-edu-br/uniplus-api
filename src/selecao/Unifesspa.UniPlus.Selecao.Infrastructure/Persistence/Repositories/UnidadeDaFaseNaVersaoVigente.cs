namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Lê a unidade da fase na configuração congelada da versão vigente do processo (<see cref="VersoesVigentes"/>). A
/// consulta projeta só o texto do envelope, sem os bytes canônicos, e herda o filtro de exclusão lógica do processo.
/// </summary>
internal sealed class UnidadeDaFaseNaVersaoVigente : IUnidadeDaFaseNaVersaoVigente
{
    private readonly UniPlusDbContext _context;
    private readonly TimeProvider _timeProvider;

    public UnidadeDaFaseNaVersaoVigente(UniPlusDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<UnidadeDaFase?> DaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken = default) =>
        FasesNoEnvelope.DaFase(await EnvelopeVigenteAsync(processoId, cancellationToken).ConfigureAwait(false), faseId);

    public async Task<UnidadeDaFase?> DaEtapaAsync(Guid processoId, Guid etapaId, CancellationToken cancellationToken = default) =>
        FasesNoEnvelope.DaEtapa(await EnvelopeVigenteAsync(processoId, cancellationToken).ConfigureAwait(false), etapaId);

    public async Task<UnidadeDaFase?> DoItemPrevistoAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken = default) =>
        FasesNoEnvelope.DoItemPrevisto(await EnvelopeVigenteAsync(processoId, cancellationToken).ConfigureAwait(false), itemPrevistoId);

    public async Task<IReadOnlyList<FaseDaVersaoPublicada>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken = default) =>
        FasesNoEnvelope.Das(await EnvelopeVigenteAsync(processoId, cancellationToken).ConfigureAwait(false));

    private Task<string?> EnvelopeVigenteAsync(Guid processoId, CancellationToken cancellationToken) =>
        _context.Vigentes(processoId, _timeProvider.GetUtcNow())
            .AsNoTracking()
            .Select(v => v.ConfiguracaoCongelada)
            .FirstOrDefaultAsync(cancellationToken);
}
