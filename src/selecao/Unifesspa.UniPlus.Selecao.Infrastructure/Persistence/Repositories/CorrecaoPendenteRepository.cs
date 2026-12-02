namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class CorrecaoPendenteRepository(UniPlusDbContext contexto, IUniPlusEncryptionService cifra, TimeProvider relogio) : ICorrecaoPendenteRepository
{
    private readonly ConteudoDaCorrecaoPendente _conteudo = new(cifra);

    public async Task<CorrecaoPendente?> ObterPorPreenchimentoAsync(Guid preenchimentoId, CancellationToken cancellationToken = default)
    {
        CorrecaoPendenteRecord? registro = await contexto.CorrecoesPendentes.SingleOrDefaultAsync(x => x.PreenchimentoId == preenchimentoId, cancellationToken).ConfigureAwait(false);
        return registro is null ? null : await _conteudo.LerAsync(registro, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CorrecoesDaInscricao> ObterDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        Dictionary<string, Guid> preenchimentos = await contexto.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.Situacao == SituacaoDoPreenchimento.Enviado
                && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null)
            .ToDictionaryAsync(p => p.FormularioCodigo!, p => p.Id, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
        List<CorrecaoPendenteRecord> registros = await contexto.CorrecoesPendentes.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<CorrecaoPendente> correcoes = [];
        foreach (CorrecaoPendenteRecord registro in registros)
            correcoes.Add(await _conteudo.LerAsync(registro, cancellationToken).ConfigureAwait(false));
        return new CorrecoesDaInscricao(inscricaoId, preenchimentos, correcoes);
    }

    public async Task GravarAsync(CorrecoesDaInscricao correcoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(correcoes);
        foreach (CorrecaoPendente correcao in correcoes.Novas)
            await AdicionarAsync(correcao, cancellationToken).ConfigureAwait(false);
        foreach (CorrecaoPendente correcao in correcoes.Alteradas)
            await AtualizarAsync(correcao, cancellationToken).ConfigureAwait(false);
    }

    private async Task AdicionarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default)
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

    private async Task AtualizarAsync(CorrecaoPendente correcao, CancellationToken cancellationToken = default)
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
