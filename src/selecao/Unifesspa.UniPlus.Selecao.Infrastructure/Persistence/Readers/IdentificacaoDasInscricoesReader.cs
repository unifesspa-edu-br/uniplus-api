namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

// As inscrições são restringidas ao processo antes de qualquer decifragem.
internal sealed class IdentificacaoDasInscricoesReader(
    UniPlusDbContext contexto, IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas)
    : IIdentificacaoDasInscricoes
{
    private readonly IdentificadoresDasInscricoes _identificadores = new(contexto, encryption, cifrasLidas);

    public async Task<IReadOnlyDictionary<Guid, string>> LerNomesAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default) =>
        await _identificadores
            .LerNomesAsync(await DoProcessoAsync(processoSeletivoId, inscricaoIds, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, string>> LerCpfsMascaradosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default) =>
        await _identificadores
            .LerCpfsMascaradosAsync(await DoProcessoAsync(processoSeletivoId, inscricaoIds, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

    private Task<Guid[]> DoProcessoAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        contexto.Set<InscricaoRecord>()
            .AsNoTracking()
            .Where(inscricao => inscricao.ProcessoSeletivoId == processoSeletivoId && inscricaoIds.Contains(inscricao.Id))
            .Select(inscricao => inscricao.Id)
            .ToArrayAsync(cancellationToken);
}
