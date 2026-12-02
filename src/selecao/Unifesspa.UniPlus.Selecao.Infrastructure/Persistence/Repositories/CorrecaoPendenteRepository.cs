namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class CorrecaoPendenteRepository(UniPlusDbContext contexto, IUniPlusEncryptionService cifra, TimeProvider relogio) : ICorrecaoPendenteRepository
{
    private readonly ConteudoDaCorrecaoPendente _conteudo = new(cifra);

    public async Task<CorrecaoPendente?> ObterPorPreenchimentoAsync(Guid preenchimentoId, CancellationToken cancellationToken = default)
    {
        CorrecaoPendenteRecord? registro = await contexto.CorrecoesPendentes.SingleOrDefaultAsync(x => x.PreenchimentoId == preenchimentoId, cancellationToken).ConfigureAwait(false);
        return registro is null ? null : await _conteudo.LerAsync(registro, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CorrecaoPendente>> ObterPorInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        List<CorrecaoPendenteRecord> registros = await contexto.CorrecoesPendentes.Where(x => x.InscricaoId == inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<CorrecaoPendente> correcoes = [];
        foreach (CorrecaoPendenteRecord registro in registros)
            correcoes.Add(await _conteudo.LerAsync(registro, cancellationToken).ConfigureAwait(false));
        return correcoes;
    }

    public async Task AdicionarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        byte[] cifrado = await _conteudo.CifrarAsync(correcao, cancellationToken).ConfigureAwait(false);
        contexto.CorrecoesPendentes.Add(new CorrecaoPendenteRecord
        {
            Id = correcao.Id,
            InscricaoId = correcao.InscricaoId,
            PreenchimentoId = correcao.PreenchimentoId,
            ConteudoCifrado = cifrado,
            CreatedAt = relogio.GetUtcNow()
        });
    }

    public async Task AtualizarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        byte[] cifrado = await _conteudo.CifrarAsync(correcao, cancellationToken).ConfigureAwait(false);
        CorrecaoPendenteRecord registro = await contexto.CorrecoesPendentes.SingleAsync(x => x.Id == correcao.Id, cancellationToken).ConfigureAwait(false);
        registro.ConteudoCifrado = cifrado;
        registro.UpdatedAt = relogio.GetUtcNow();
    }

    public async Task RemoverAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        CorrecaoPendenteRecord registro = await contexto.CorrecoesPendentes.SingleAsync(x => x.Id == correcao.Id, cancellationToken).ConfigureAwait(false);
        contexto.CorrecoesPendentes.Remove(registro);
    }
}
